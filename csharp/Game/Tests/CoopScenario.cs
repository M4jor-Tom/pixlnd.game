using System.Text.Json;
using Godot;
using Pixlnd.Game.Meta;

namespace Pixlnd.Game.Tests;

// Runs in a different OS process from the server and the other ordinary transport client.
public static class CoopScenario
{
    private sealed record Receipt(string Credential, string World, string Hero, double[] Position, string Portable);
    public static async Task Run(Main game, string[] args)
    {
        var clients = new List<ClientSession>();
        StreamWriter? timeline = null;
        try
        {
            string Value(string key) => args.Single(a => a.StartsWith(key + "=", StringComparison.Ordinal))[(key.Length + 1)..];
            var name = Value("--coop-client"); var output = Value("--save-dir"); var port = int.Parse(Value("--port"), System.Globalization.CultureInfo.InvariantCulture);
            var resume = args.Contains("--resume");
            timeline = new StreamWriter(Path.Combine(output, name + (resume ? "-resume" : "-live") + "-timeline.jsonl")) { AutoFlush = true };
            var receiptFile = Path.Combine(output, name + ".json");
            var previous = resume ? JsonSerializer.Deserialize<Receipt>(File.ReadAllText(receiptFile))! : null;
            static void Check(bool ok, string detail) { if (!ok) throw new InvalidOperationException(detail); GD.Print($"CHECK {DateTimeOffset.UtcNow:O} ticks={Time.GetTicksMsec()} {detail}"); }
            async Task Wait(Func<bool> condition, string detail, int seconds = 30)
            {
                var until = Time.GetTicksMsec() + (ulong)seconds * 1000;
                while (!condition() && Time.GetTicksMsec() < until) await game.Frames(1);
                if (!condition()) GD.Print("CLIENT DIAGNOSTICS " + string.Join("; ", clients.Select(c => $"{c.Diagnostic ?? "ok"}, elapsed={c.Latest?.Elapsed}, party={c.Latest?.Actors.Count(a => a.Id.StartsWith("hero-", StringComparison.Ordinal) && a.Connected)}")));
                Check(condition(), detail);
            }
            ClientSession New()
            {
                var client = new ClientSession(); game.AddChild(client); clients.Add(client);
                var index = clients.Count;
                client.Received += m => timeline.WriteLine(JsonSerializer.Serialize(new
                {
                    utc = DateTimeOffset.UtcNow,
                    ticks = Time.GetTicksMsec(),
                    client = index,
                    type = m.Type,
                    sequence = m.Sequence,
                    snapshot = m.SnapshotSequence,
                    elapsed = m.Snapshot?.Elapsed,
                    party = m.Snapshot?.Actors.Count(a => a.Id.StartsWith("hero-", StringComparison.Ordinal) && a.Connected),
                    accepted = m.Accepted,
                    diagnostic = m.Diagnostic
                }));
                return client;
            }
            var client = New(); client.Connect("127.0.0.1", port, game.Catalog, previous?.Credential, name: name);
            await Wait(() => client.Latest is not null || client.Diagnostic is not null, "Hello completed");
            Check(client.Connected && client.Latest is not null, "Real ENet client admitted: " + (client.Diagnostic ?? "ok"));
            var welcome = client.Welcome!;
            var credential = previous?.Credential ?? welcome.Credential!;
            Check(SessionProtocol.HeroId(credential) == welcome.Hero, "Server-issued credential owns exact hero");
            var initial = client.Latest!;
            var own = initial.Actors.Single(a => a.Id == welcome.Hero);
            var coins = initial.OwnHero.State.Coins;
            async Task<ServerMessage> Action(ClientMessage intent, bool accepted)
            {
                var seq = client.Request(intent);
                client.Acknowledgements.Remove(seq);
                await Wait(() => client.Acknowledgements.ContainsKey(seq), "Action acknowledged");
                var ack = client.Acknowledgements[seq]; Check(ack.Accepted == accepted, intent.Action + " authority result"); return ack;
            }
            if (args.Contains("--party-only") || args.Contains("--lifecycle-only"))
            {
                // Alice's first one-player snapshot precedes Bob's process startup in this minimized late-join check.
                if (name == "Alice")
                {
                    Check(initial.Actors.Count(a => a.Connected && a.Id.StartsWith("hero-", StringComparison.Ordinal)) == 1, "Late-join fixture starts with one player");
                    File.WriteAllText(Path.Combine(output, "alice-ready"), "ready");
                }
                bool TwoPlayers() => client.Latest!.Actors.Count(a => a.Connected && a.Id.StartsWith("hero-", StringComparison.Ordinal)) == 2;
                await Wait(TwoPlayers, "Two independent peers share a world");
                File.WriteAllText(Path.Combine(output, name + "-party"), "ready");
                var other = name == "Alice" ? "Bob" : "Alice";
                await Wait(() => File.Exists(Path.Combine(output, other + "-party")), "Both peers observed two players before actions");
                await Action(new ClientMessage { Type = "action", Action = "move", X = name == "Alice" ? 1 : -1, Z = 0 }, true);
                await game.Frames(12);
                await Action(new ClientMessage { Type = "action", Action = "move", X = 0, Z = 0 }, true);
                await Wait(() => Math.Abs(client.Latest!.Actors.Single(a => a.Id == welcome.Hero).Position[0] - own.Position[0]) > 0.1, "Normal party movement replicated");
                await Action(new ClientMessage { Type = "action", Action = "save" }, true);
                var elapsed = client.Latest!.Elapsed;
                await Wait(() => client.Latest!.Elapsed > elapsed && TwoPlayers(), "Fresh two-player snapshot after acknowledged save");
                File.WriteAllText(Path.Combine(output, name + "-done"), "ready");
                await Wait(() => File.Exists(Path.Combine(output, other + "-done")), "Both peers completed normal party actions");
                await Action(new ClientMessage { Type = "action", Action = "leave" }, true);
                if (args.Contains("--lifecycle-only"))
                {
                    var committed = SessionProtocol.Bytes(client.Latest!.OwnHero);
                    File.WriteAllText(Path.Combine(output, name + "-left"), "ready");
                    await Wait(() => File.Exists(Path.Combine(output, other + "-left")), "Both peers received durable leave acknowledgements");
                    client.Connect("127.0.0.1", port, game.Catalog, credential);
                    await Wait(() => client.Latest is not null || client.Diagnostic is not null, "Valid-action live reconnect completed");
                    Check(client.Connected && client.Latest is not null && client.Welcome!.Hero == welcome.Hero && client.Welcome.World == welcome.World && client.Welcome.Session != welcome.Session, "Valid-action reconnect has fresh bound session: " + client.Lifecycle);
                    Check(SessionProtocol.Bytes(client.Latest!.OwnHero).SequenceEqual(committed), "Valid-action reconnect preserves portable progress");
                    await Action(new ClientMessage { Type = "action", Action = "save" }, true);
                    await Action(new ClientMessage { Type = "action", Action = "leave" }, true);
                }
                GD.Print("PASS party-snapshot " + name); game.GetTree().Quit(); return;
            }
            if (resume)
            {
                Check(welcome.World == previous!.World && welcome.Hero == previous.Hero, "Cold process retained world and ownership");
                Check(SessionProtocol.Bytes(initial.OwnHero).SequenceEqual(Convert.FromBase64String(previous.Portable)), "Cold process retained exact portable progress");
                Check(own.Position.Zip(previous.Position).All(p => Math.Abs(p.First - p.Second) < 0.1), "Cold process retained authoritative feet");
            }
            if (!resume && name == "Alice")
            {
                async Task Rejected(ClientMessage hello, string text)
                {
                    var other = New(); other.Connect("127.0.0.1", port, hello);
                    await Wait(() => other.Diagnostic is not null, text);
                    Check(other.Diagnostic!.Contains(text, StringComparison.OrdinalIgnoreCase), "Located " + text); other.Close();
                }
                var unavailable = New(); unavailable.Connect("127.0.0.1", int.Parse(Value("--unreachable-port"), System.Globalization.CultureInfo.InvariantCulture), game.Catalog);
                await Wait(() => unavailable.Diagnostic is not null, "Nonresponding endpoint has a bounded diagnostic", 15);
                Check(!unavailable.Connected, "Failed endpoint grants no session"); unavailable.Close();
                var greeting = new ClientMessage { Type = "hello", Protocol = SessionProtocol.Version, DataHash = game.Catalog.DataHash, Race = "human", ClassId = "mage", Name = "Third" };
                await Rejected(greeting with { Protocol = 2 }, "version mismatch");
                await Rejected(greeting with { DataHash = new string('0', 64) }, "data mismatch");
                await Rejected(new ClientMessage { Type = "hello", Protocol = 1, DataHash = game.Catalog.DataHash, Credential = SessionProtocol.NewCredential() }, "ownership rejected");
                await Rejected(new ClientMessage { Type = "hello", Protocol = 1, DataHash = game.Catalog.DataHash, Credential = credential }, "already connected");
                File.WriteAllText(Path.Combine(output, "alice-ready"), "ready");
            }
            await Wait(() => client.Latest!.Actors.Count(a => a.Id.StartsWith("hero-", StringComparison.Ordinal) && a.Connected) == 2, "Two independent peers share a world");
            if (!resume && name == "Bob")
            {
                var third = New(); third.Connect("127.0.0.1", port, game.Catalog, name: "Third");
                await Wait(() => third.Diagnostic is not null, "Capacity reply");
                Check(third.Diagnostic == "Server full", "Configured capacity enforced before character creation"); third.Close();
            }
            if (!resume)
            {
                var sign = name == "Alice" ? 1 : -1;
                for (var tick = 0; tick < 10; tick++)
                {
                    await Action(new ClientMessage { Type = "action", Action = "move", X = sign, Z = 0 }, true);
                    await game.Frames(6);
                }
                await Action(new ClientMessage { Type = "action", Action = "move", X = 0, Z = 0 }, true);
                await Wait(() => Math.Abs(client.Latest!.Actors.Single(a => a.Id == welcome.Hero).Position[0] - own.Position[0]) > 1, "Server native simulation moves bounded intentions");
                var moved = client.Latest!.Actors.Single(a => a.Id == welcome.Hero);
                Check(Math.Abs(moved.Position[0] - own.Position[0]) < 30, "No client position or speed injection");
                await Action(new ClientMessage { Type = "action", Action = "pick_up", Target = "missing-drop" }, false);
                await Action(new ClientMessage { Type = "action", Action = "buy", Service = "weapon-shop", Target = "missing-offer" }, false);
                await Action(new ClientMessage { Type = "action", Action = "unequip", Slot = "main-hand" }, true);
                await Action(new ClientMessage { Type = "action", Action = "save" }, true);
                await Wait(() => !client.Latest!.OwnHero.State.Equipment.ContainsKey("main-hand"), "Progress replicated from authority");
                Check(client.Latest!.OwnHero.State.Coins == coins, "Rejected transactions preserve money");
            }
            await Action(new ClientMessage { Type = "action", Action = "save" }, true);
            var finalElapsed = client.Latest!.Elapsed;
            await Wait(() => client.Latest!.Elapsed > finalElapsed, "Fresh snapshot after commit");
            var snapshot = client.Latest!;
            var feet = snapshot.Actors.Single(a => a.Id == welcome.Hero).Position;
            File.WriteAllText(receiptFile, JsonSerializer.Serialize(new Receipt(credential, welcome.World!, welcome.Hero!, feet, Convert.ToBase64String(SessionProtocol.Bytes(snapshot.OwnHero)))));
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(receiptFile, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            File.WriteAllText(Path.Combine(output, name + (resume ? "-resumed" : "-done")), "ready");
            var counterpart = name == "Alice" ? "Bob" : "Alice";
            await Wait(() => File.Exists(Path.Combine(output, counterpart + (resume ? "-resumed" : "-done"))), "Other process completed checkpoint checks");
            // Replay uses the same server-bound sequence but cannot mutate twice.
            var save = client.Acknowledgements.Keys.Max();
            ServerMessage? rejection = null;
            client.Received += m => { if (m.Type == "ack" && m.Sequence == save && !m.Accepted) rejection = m; };
            client.Send(new ClientMessage { Type = "action", Action = "unequip", Slot = "main-hand", Session = welcome.Session, Sequence = save });
            await Wait(() => rejection is not null, "Replayed transaction rejected");
            ServerMessage? sessionRejection = null;
            client.Received += m => { if (m.Type == "ack" && m.Sequence == save + 1 && !m.Accepted) sessionRejection = m; };
            client.Send(new ClientMessage { Type = "action", Action = "unequip", Slot = "main-hand", Session = "wrong-session", Sequence = save + 1 });
            await Wait(() => sessionRejection is not null, "Foreign session token rejected without consuming own sequence");
            await Action(new ClientMessage { Type = "action", Action = "leave" }, true);
            client.Close();
            client.Connect("127.0.0.1", port, game.Catalog, credential);
            await Wait(() => client.Latest is not null || client.Diagnostic is not null, "Live reconnect completed");
            Check(client.Connected && client.Welcome!.Hero == welcome.Hero && client.Welcome.World == welcome.World && client.Welcome.Session != welcome.Session, "Live reconnect binds resident to a fresh server session: " + client.Lifecycle);
            Check(SessionProtocol.Bytes(client.Latest!.OwnHero).SequenceEqual(SessionProtocol.Bytes(snapshot.OwnHero)), "Live reconnect retains committed portable progress");
            await Action(new ClientMessage { Type = "action", Action = "leave" }, true);
            client.Close(); GD.Print("PASS coop-client " + name + (resume ? " cold resume" : " live authority")); game.GetTree().Quit();
        }
        catch (Exception ex) { GD.PushError(ex.ToString()); game.GetTree().Quit(1); }
        finally { foreach (var client in clients) client.Close(); timeline?.Dispose(); }
    }
}
