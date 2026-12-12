using System.Text.Json;
using Godot;
using Pixlnd.Domain.Generated;
using Pixlnd.Domain.Simulation;
using Pixlnd.Game.Meta;

namespace Pixlnd.Game.Tests;

internal static class InteractiveClientChecks
{
    private sealed record Receipt(string World, string Hero, string Portable, double[] Position);
    internal static async Task Run(Main game, string[] args)
    {
        StreamWriter? timeline = null;
        Action<ServerMessage>? received = null;
        Action<ClientMessage>? requested = null;
        try
        {
            string Value(string key) => args.Single(a => a.StartsWith(key + "=", StringComparison.Ordinal))[(key.Length + 1)..];
            var name = Value("--interactive-client"); var output = Value("--save-dir"); var port = int.Parse(Value("--port")); var resume = args.Contains("--resume"); var solo = args.Contains("--solo");
            var play = game.Play!; var phase = resume ? "cold" : "live"; var lifecycleOnly = args.Contains("--lifecycle-only");
            timeline = new StreamWriter(Path.Combine(output, name + "-" + phase + "-timeline.jsonl")) { AutoFlush = true };
            long consumedSequence = 0, releaseSequence = 0;
            var awaitingRelease = false;
            received = m =>
            {
                if (m.Type == "snapshot") consumedSequence = m.Sequence;
                timeline.WriteLine(JsonSerializer.Serialize(new { utc = DateTimeOffset.UtcNow, type = m.Type, sequence = m.Sequence, snapshot = m.SnapshotSequence, elapsed = m.Snapshot?.Elapsed, own = m.Snapshot?.Actors.SingleOrDefault(a => a.Id == play.Client.Welcome?.Hero)?.Position, party = m.Snapshot?.Actors.Count(a => a.Appearance is not null), accepted = m.Accepted, diagnostic = m.Diagnostic }));
            };
            requested = m =>
            {
                if (awaitingRelease && releaseSequence == 0 && m.Action == "move" && m.X == 0 && m.Z == 0)
                {
                    releaseSequence = m.Sequence!.Value;
                    timeline.WriteLine(JsonSerializer.Serialize(new { utc = DateTimeOffset.UtcNow, type = "release-request", sequence = releaseSequence }));
                }
            };
            play.Client.Requested += requested;
            void ContextPose(string stage)
            {
                var own = Position.From(play.Own!.Position);
                var vendor = Position.From(play.Snapshot!.Services.Single(n => n.Service == "item-shop").Position);
                timeline.WriteLine(JsonSerializer.Serialize(new { utc = DateTimeOffset.UtcNow, type = "context-pose", stage, elapsed = play.Snapshot.Elapsed, own = own.ToList(), vendor = vendor.ToList(), horizontal = (vendor - own).HorizontalLength, distance = (vendor - own).Length, radius = game.Settlement.Npc.InteractRadius, direction = play.Direction.ToList(), yaw = play.Camera!.Yaw }));
            }
            play.Client.Received += received;
            async Task Wait(Func<bool> condition, string detail, int seconds = 35)
            {
                var until = Time.GetTicksMsec() + (ulong)seconds * 1000;
                while (!condition() && Time.GetTicksMsec() < until && play.Panel != "error") await game.Frames(1);
                WorldSceneChecks.Require(condition(), detail + " · " + play.Message); GD.Print("CHECK " + DateTimeOffset.UtcNow.ToString("O") + " " + detail);
            }
            void PressKey(Key key, bool pressed = true)
            {
                game.GetViewport().PushInput(new InputEventKey { PhysicalKeycode = key, Pressed = pressed }, true);
            }
            async Task Click(string text)
            {
                await game.Frames(2);
                GD.Print($"CLIENT UI {DateTimeOffset.UtcNow:O} click {text}: {play.Lifecycle}");
                var button = play.FindChildren("*", "Button", true, false).OfType<Button>().Single(b => b.Text == text);
                var scroll = button.GetParent(); while (scroll is not null && scroll is not ScrollContainer) scroll = scroll.GetParent();
                (scroll as ScrollContainer)?.EnsureControlVisible(button);
                await game.Frames(2);
                button = play.FindChildren("*", "Button", true, false).OfType<Button>().Single(b => b.Text == text);
                var point = button.GlobalPosition + button.Size / 2;
                foreach (var pressed in new[] { true, false }) game.GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = point, GlobalPosition = point }, true);
                await game.Frames(2);
            }
            var greeting = new ClientMessage { Type = "hello", Protocol = SessionProtocol.Version, DataHash = game.Catalog.DataHash, Race = name == "Alice" ? "goblin" : "human", ClassId = name == "Alice" ? "mage" : "warrior", Name = name, Gender = Gender.Female, HairRgb = [130, 50, 20] };
            var receiptPath = Path.Combine(output, name + ".receipt.json");
            var previous = resume ? JsonSerializer.Deserialize<Receipt>(File.ReadAllText(receiptPath))! : null;
            var edits = play.FindChildren("*", "LineEdit", true, false).OfType<LineEdit>().ToArray();
            var address = args.FirstOrDefault(a => a.StartsWith("--address=", StringComparison.Ordinal))?[10..] ?? "127.0.0.1";
            foreach (var edit in edits.Where(e => e.Text == "127.0.0.1")) edit.Text = address;
            edits.Single(e => e.MaxLength == 16).Text = name;
            edits.Single(e => e.MaxLength == 48).Text = "interactive-world";
            play.FindChildren("*", "SpinBox", true, false).OfType<SpinBox>().Single().Value = port;
            var choices = play.FindChildren("*", "OptionButton", true, false).OfType<OptionButton>().ToArray();
            foreach (var value in new[] { greeting.Race!, greeting.ClassId! })
            {
                var choice = choices.Single(o => Enumerable.Range(0, o.ItemCount).Any(i => o.GetItemText(i) == value));
                choice.Select(Enumerable.Range(0, choice.ItemCount).Single(i => choice.GetItemText(i) == value));
            }
            choices.Single(o => o.ItemCount == 2).Select(1);
            play.FindChildren("*", "ColorPickerButton", true, false).OfType<ColorPickerButton>().Single().Color = new(130f / 255, 50f / 255, 20f / 255);
            WorldSceneChecks.Require(!play.FindChildren("*", "Button", true, false).OfType<Button>().Single(b => b.Text == "Goals / captives").Visible, "Launcher does not offer inactive gameplay controls");
            if (!resume) await game.Capture(name + "-launcher.png");
            await Click(resume ? name == "Alice" ? "Start local world + Resume selected hero" : "Resume at saved address" : name == "Alice" ? solo ? "Solo · NEW hero" : "Host · NEW hero" : "Join · NEW hero");
            await Wait(() => play.Own is not null && play.Panel.Length == 0, "Real dedicated client viewport initialized");
            WorldSceneChecks.Require(game.World is null && game.Hero is null, "Interactive path has no embedded authority or preview hero");
            WorldSceneChecks.Require(play.Snapshot!.OwnHero.Name == name && play.Snapshot.OwnHero.Gender == Gender.Female && play.Snapshot.OwnHero.Race == greeting.Race && play.Snapshot.OwnHero.State.ClassId == greeting.ClassId, "Created identity matches authoritative HUD/avatar binding");
            WorldSceneChecks.Require(play.Profiles.Load().Single().World == play.Client.Welcome!.World, "Private reconnect profile stored for the admitted world");
            if (resume)
            {
                WorldSceneChecks.Require(previous!.World == play.Client.Welcome!.World && previous.Hero == play.Own!.Id, "Cold dedicated restart retained exact world and hero");
                WorldSceneChecks.Require(Convert.ToBase64String(SessionProtocol.Bytes(play.Snapshot.OwnHero)) == previous.Portable, "Cold restart retained exact sold-item/earned-coins/equipment progress");
                WorldSceneChecks.Require(play.Own!.Position.Zip(previous.Position).All(p => Math.Abs(p.First - p.Second) < 0.1), "Cold restart retained authoritative feet");
            }
            if (name == "Alice") File.WriteAllText(Path.Combine(output, "alice-" + phase + "-ready"), "ready");
            await Wait(() => play.Snapshot!.Actors.Count(a => a.Appearance is not null) == (solo ? 1 : 2) && play.AvatarCount >= (solo ? 1 : 2), solo ? "Solo viewport uses its separate dedicated authority" : "Two independent interactive peers and remote avatars share one world");
            if (name == "Bob") await Wait(() => File.Exists(Path.Combine(output, "Alice-" + phase + "-done")), "One real viewport owns focus while exercising controls");
            DisplayServer.WindowMoveToForeground(); await game.Frames(8);
            await Wait(() => DisplayServer.WindowIsFocused(), "Actual native window owns focus");
            if (!resume && !lifecycleOnly)
            {
                PressKey(Key.B);
                await Wait(() => play.Panel == "inventory", "Live authoritative inventory panel opens");
                await Click("Unequip slot");
                await Wait(() => !play.Snapshot!.OwnHero.State.Equipment.ContainsKey("main-hand"), "Native explicit equipment operation persists on the server");
                await game.Capture(name + "-inventory.png");
                PressKey(Key.Escape); await game.Frames(3); PressKey(Key.B);
                await Wait(() => play.Panel == "inventory", "Reopening a live panel does not retain freed native controls");
                PressKey(Key.Escape); PressKey(Key.X); await game.Capture(name + "-skills.png"); PressKey(Key.Escape);
                var target = Position.From(play.Snapshot!.Services.Single(n => n.Service == "item-shop").Position);
                var approachUntil = Time.GetTicksMsec() + 35000;
                async Task ApproachWait(Func<bool> condition, string detail)
                {
                    while (!condition() && Time.GetTicksMsec() < approachUntil && play.Panel != "error") await game.Frames(1);
                    WorldSceneChecks.Require(condition(), detail + " · " + play.Message);
                }
                do
                {
                    var direction = (target - Position.From(play.Own!.Position)).Horizontal.Normalized;
                    var yaw = Math.Atan2(-direction.X, -direction.Z);
                    var dx = (play.Camera!.Yaw - yaw) / game.Design.Camera.Sensitivity;
                    game.GetViewport().PushInput(new InputEventMouseMotion { Relative = new((float)dx, 0) }, true);
                    PressKey(Key.W);
                    await ApproachWait(() => (Position.From(play.Own!.Position) - target).HorizontalLength < game.Settlement.Npc.InteractRadius * 0.6, "Native keyboard moves authoritative hero to actual vendor");
                    ContextPose("approach");
                    releaseSequence = 0; awaitingRelease = true;
                    PressKey(Key.W, false); ContextPose("released");
                    await ApproachWait(() => releaseSequence > 0 && play.Client.Acknowledgements.TryGetValue(releaseSequence, out var ack) && ack.Accepted, "Authority acknowledges ordinary keyboard release");
                    awaitingRelease = false;
                    await ApproachWait(() => consumedSequence >= releaseSequence, "New authority snapshot consumes released movement");
                    var releasePose = Position.From(play.Own!.Position); var releaseElapsed = play.Snapshot!.Elapsed;
                    await ApproachWait(() =>
                    {
                        if (play.Snapshot!.Elapsed <= releaseElapsed) return false;
                        var at = Position.From(play.Own!.Position);
                        if (at == releasePose) return true;
                        releasePose = at; releaseElapsed = play.Snapshot.Elapsed; return false;
                    }, "Newer authority snapshot confirms stationary feet");
                    ContextPose("stationary");
                    WorldSceneChecks.Require(Time.GetTicksMsec() < approachUntil, "Vendor approach retains original 35-second deadline");
                } while ((Position.From(play.Own!.Position) - target).Length > game.Settlement.Npc.InteractRadius);
                ContextPose("press"); PressKey(Key.E);
                await Wait(() => play.Panel == "shop", "Contextual E opens real nearby service");
                var coins = play.Snapshot!.OwnHero.State.Coins; var bagCount = play.Snapshot.OwnHero.State.Bag.Sum(i => (int)i.Count);
                var saleIndex = play.Snapshot.OwnHero.State.Bag.FindIndex(item => item.Type == "weapon");
                play.FindChildren("*", "OptionButton", true, false).OfType<OptionButton>().Single().Select(saleIndex);
                await Click("Sell selected bag entry");
                await Wait(() => play.Snapshot!.OwnHero.State.Coins > coins && play.Snapshot.OwnHero.State.Bag.Sum(i => (int)i.Count) < bagCount, "Explicit native sale earns persistent coins and consumes actual carried item");
                await game.Capture(name + "-vendor.png");
                PressKey(Key.Escape);
                PressKey(Key.W); play._Notification((int)Node.NotificationApplicationFocusOut); var stopped = Position.From(play.Own!.Position); await game.Frames(20);
                WorldSceneChecks.Require((Position.From(play.Own.Position) - stopped).HorizontalLength < 0.7, "Focus loss releases movement over ENet");
                play._Notification((int)Node.NotificationApplicationFocusIn);
            }
            await game.Capture(name + "-" + phase + "-world.png");
            PressKey(Key.Escape); await Click("Save now");
            await Wait(() => play.Message.StartsWith("save: accepted", StringComparison.Ordinal), "Visible Save now gets durable server acknowledgement");
            var elapsed = play.Snapshot!.Elapsed; await Wait(() => play.Snapshot!.Elapsed > elapsed, "Fresh snapshot after explicit save");
            if (!resume) File.WriteAllText(receiptPath, JsonSerializer.Serialize(new Receipt(play.Client.Welcome!.World!, play.Own!.Id, Convert.ToBase64String(SessionProtocol.Bytes(play.Snapshot!.OwnHero)), play.Own.Position)));
            File.WriteAllText(Path.Combine(output, name + "-" + phase + "-done"), "done");
            var other = name == "Alice" ? "Bob" : "Alice";
            if (!solo) await Wait(() => File.Exists(Path.Combine(output, other + "-" + phase + "-done")), "Both viewports completed persistent-state checks");
            if (name == "Alice" && !solo) await Wait(() => File.Exists(Path.Combine(output, "Bob-" + phase + "-left")), "Guest leaves before owned host stops");
            await Click("Save + Leave (stop owned host)");
            await Wait(() => play.Panel == "launch", "Durable leave and owned child shutdown complete");
            if (!resume && name == "Bob")
            {
                var oldSession = play.Client.Welcome!.Session;
                await Click("Resume at saved address");
                await Wait(() => play.Panel.Length == 0 && play.Own is not null, "Native Resume reconnects to the still-live host");
                WorldSceneChecks.Require(play.Client.Connected && play.Client.Welcome!.Session != oldSession, "Live Resume binds a fresh admitted session");
                var saved = JsonSerializer.Deserialize<Receipt>(File.ReadAllText(receiptPath))!;
                WorldSceneChecks.Require(play.Own!.Id == saved.Hero && play.Client.Welcome!.World == saved.World && Convert.ToBase64String(SessionProtocol.Bytes(play.Snapshot!.OwnHero)) == saved.Portable, "Live reconnect retains hero ownership and exact persistent progress");
                await game.Capture("Bob-live-rejoined.png");
                PressKey(Key.Escape);
                WorldSceneChecks.Require(play.Panel == "menu", "Post-Resume Escape opens leave menu: " + play.Lifecycle);
                await Click("Save + Leave (stop owned host)");
                await Wait(() => play.Panel == "launch", "Reconnected guest leaves durably again");
            }
            File.WriteAllText(Path.Combine(output, name + "-" + phase + "-left"), "left");
            GD.Print("PASS interactive-client " + name + " " + phase); game.GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString()); game.Play?.Leave();
            var until = Time.GetTicksMsec() + 12000;
            while (game.Play?.Panel != "launch" && Time.GetTicksMsec() < until) await game.Frames(1);
            game.GetTree().Quit(1);
        }
        finally
        {
            if (received is not null) game.Play!.Client.Received -= received;
            if (requested is not null) game.Play!.Client.Requested -= requested;
            timeline?.Dispose();
        }
    }
}
