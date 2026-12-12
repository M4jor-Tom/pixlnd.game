using System.Numerics;
using System.Runtime.InteropServices;
using Godot;
using Pixlnd.Domain;
using Pixlnd.Domain.Generated;
using Pixlnd.Domain.Simulation;
using Pixlnd.Domain.Storage;

namespace Pixlnd.Game.Meta;

public partial class ServerSession : Node
{
    private sealed class PeerState
    {
        public string? Hero;
        public string Session = SessionProtocol.NewCredential();
        public long Sequence, SnapshotSent, SnapshotAck;
        public bool Ready;
        public ulong SnapshotAt;
        public ulong Joined = Time.GetTicksMsec(), LastInput = Time.GetTicksMsec(), Window = Time.GetTicksMsec();
        public int Packets;
        public ulong CloseAt;
    }
    private readonly Dictionary<int, PeerState> peers = [];
    private ENetMultiplayerPeer transport = null!;
    private CheckpointStore? store;
    private Catalog catalog = null!;
    public Expedition World { get; private set; } = null!;
    public ServerPhysics Physics { get; private set; } = null!;
    private int capacity;
    private double snapshotAt, saveAt, savedElapsed = -1;
    private string SaveStatus => World.Elapsed == savedElapsed ? "saved" : "pending";
    private int receiptCount;
    private long revision;
    private bool started, stopped;
    private int shutdownRequested;
    private string? shutdownFile;
    private PosixSignalRegistration? termination;
    private ConsoleCancelEventHandler? cancel;

    public void Start(Catalog admitted, string[] args)
    {
        catalog = admitted;
        string? Value(string key) => args.FirstOrDefault(a => a.StartsWith(key + "=", StringComparison.Ordinal))?[(key.Length + 1)..];
        var root = Value("--save-dir") ?? throw new ArgumentException("Dedicated server requires explicit absolute --save-dir in a new pixlnd-csharp root");
        var port = int.Parse(Value("--port") ?? "12345", System.Globalization.CultureInfo.InvariantCulture);
        capacity = int.Parse(Value("--max-players") ?? "4", System.Globalization.CultureInfo.InvariantCulture);
        if (port is < 1 or > 65535 || capacity is < 1 or > 4087) throw new ArgumentException("Port/capacity outside ENet limits");
        if (Value("--pvp") is { } pvp && pvp != "false") throw new ArgumentException("This expedition transport supports PvP off only");
        shutdownFile = Value("--shutdown-file");
        if (shutdownFile is not null && !Path.IsPathFullyQualified(shutdownFile)) throw new ArgumentException("Shutdown file must be absolute");
        store = CheckpointStore.Open(catalog, root);
        World = store.Load() ?? new Expedition(catalog, long.Parse(Value("--seed") ?? catalog.Generators.Design.Terrain.SeedDefault.ToString(), System.Globalization.CultureInfo.InvariantCulture));
        Physics = new(); AddChild(Physics); Physics.Setup(World, catalog.Generators.Design);
        transport = new ENetMultiplayerPeer();
        transport.SetBindIP(Value("--listen") ?? "*");
        var error = transport.CreateServer(port, capacity + 8, 2);
        if (error != Error.Ok) throw new IOException("ENet listen failed: " + error);
        // Deliberately never attach to SceneMultiplayer: no RPC or Variant object decoding path exists.
        transport.PeerConnected += id => { peers.Add((int)id, new PeerState()); GD.Print($"SERVER {DateTimeOffset.UtcNow:O} peer={id} connected"); };
        transport.PeerDisconnected += id => Disconnect((int)id);
        GetTree().AutoAcceptQuit = false;
        cancel = (_, e) => { e.Cancel = true; Interlocked.Exchange(ref shutdownRequested, 1); };
        Console.CancelKeyPress += cancel;
        if (OperatingSystem.IsLinux()) termination = PosixSignalRegistration.Create(PosixSignal.SIGTERM, ctx => { ctx.Cancel = true; Interlocked.Exchange(ref shutdownRequested, 1); });
        started = true;
        GD.Print($"SERVER READY port={port} capacity={capacity} world={World.Id} data={catalog.DataHash} residents={World.Heroes.Count}");
    }

    public override void _PhysicsProcess(double delta)
    {
        if (stopped || transport is null) return;
        try
        {
            if (Volatile.Read(ref shutdownRequested) != 0 || shutdownFile is not null && File.Exists(shutdownFile)) { Stop(); GetTree().Quit(); return; }
            transport.Poll();
            var polledAt = Time.GetTicksMsec();
            for (var n = 0; n < 256 && transport.GetAvailablePacketCount() > 0; n++)
            {
                var peer = transport.GetPacketPeer(); var packet = transport.GetPacket();
                if (!peers.TryGetValue(peer, out var state) || state.CloseAt != 0) continue;
                var now = Time.GetTicksMsec();
                if (now - state.Window >= 1000) { state.Window = now; state.Packets = 0; }
                if (++state.Packets > 120) { Reject(peer, "Input rate exceeded"); continue; }
                ClientMessage request;
                try { request = SessionProtocol.Read<ClientMessage>(packet); }
                catch (Exception ex) when (ex is System.Text.Json.JsonException or ArgumentException) { Reject(peer, "Malformed intent packet"); continue; }
                if (state.Hero is null) Admit(peer, state, request);
                else if (request.Type == "snapshot_ack")
                {
                    if (SessionProtocol.ValidSnapshotAck(request) && request.Session == state.Session && request.Sequence == state.SnapshotSent)
                    { state.Ready = true; state.SnapshotAck = request.Sequence.Value; GD.Print($"SERVER {DateTimeOffset.UtcNow:O} peer={peer} snapshot_ack={state.SnapshotAck}"); }
                    else Reject(peer, "Invalid snapshot acknowledgement");
                }
                else Act(peer, state, request);
            }
            foreach (var (peer, state) in peers.ToArray())
            {
                // Deadline evaluation uses the poll boundary, not time spent building another peer's geometry.
                var now = polledAt;
                if (state.CloseAt != 0 && now >= state.CloseAt) { transport.DisconnectPeer(peer, true); Disconnect(peer); }
                else if (state.Hero is null && now - state.Joined > 10000) Reject(peer, "Hello timeout");
                else if (!state.Ready && now >= state.Joined && now - state.Joined > 10000) Reject(peer, "Session readiness timeout");
                else if (state.Hero is { } id && now >= state.LastInput && now - state.LastInput > 750)
                {
                    World.Move(id, default); World.Block(id, false); World.Charge(id, false); World.Climb(id, false);
                }
            }
            Physics.Synchronize();
            World.Advance(Math.Min(delta, 1));
            if (World.Heroes.Count > 0 && (World.Elapsed >= saveAt || receiptCount != World.RewardReceipts.Count)) Save();
            if (World.Elapsed >= snapshotAt)
            {
                foreach (var (peer, state) in peers.Where(p => p.Value.Hero is not null && p.Value.CloseAt == 0).ToArray()) SendSnapshot(peer, state, polledAt);
                snapshotAt = World.Elapsed + 0.1;
            }
        }
        catch (Exception ex) { Fail(ex); }
    }

    private void Admit(int peer, PeerState state, ClientMessage request)
    {
        var preparingAt = Time.GetTicksMsec();
        GD.Print($"SERVER {DateTimeOffset.UtcNow:O} peer={peer} hello received reconnect={request.Credential is not null}");
        if (!SessionProtocol.ValidHello(request)) { Reject(peer, "Invalid hello"); return; }
        if (request.Protocol != SessionProtocol.Version) { Reject(peer, "Protocol version mismatch"); return; }
        if (request.DataHash != catalog.DataHash) { Reject(peer, "Ontology/data mismatch"); return; }
        if (peers.Values.Count(p => p.Hero is not null && p.CloseAt == 0) >= capacity) { Reject(peer, "Server full"); return; }
        string heroId; string? credential = null;
        if (request.Credential is { } supplied)
        {
            try { heroId = SessionProtocol.HeroId(supplied); }
            catch (ArgumentException) { Reject(peer, "Reconnect ownership rejected"); return; }
            if (!World.Heroes.TryGetValue(heroId, out var resident) || resident.Connected) { Reject(peer, "Reconnect ownership rejected or already connected"); return; }
            World.SetConnected(heroId, true);
        }
        else
        {
            if (!catalog.Get<RacesSource>("races").Entries.Any(e => e.Key == request.Race && e.Value.Playable)
                || !catalog.Get<ClassesSource>("classes").Entries.Any(e => e.Key == request.ClassId)
                || request.Name is not { Length: >= 2 and <= 16 } || request.Name.Any(c => c < 32 || c > 126))
            { Reject(peer, "Invalid character creation selection"); return; }
            credential = SessionProtocol.NewCredential(); heroId = SessionProtocol.HeroId(credential);
            var appearance = new Appearance { Id = "appearance-" + heroId };
            if (request.HairRgb is { } rgb) appearance.HairRgb = new(new List<BigInteger>(rgb.Select(v => new BigInteger(v))));
            World.CreateHero(heroId, request.Race!, request.ClassId!, request.Name, request.Gender ?? Gender.Male, appearance);
        }
        state.Hero = heroId; state.LastInput = Time.GetTicksMsec();
        Save(); // Never issue a reconnect capability until its resident graph is durable.
        Physics.Synchronize();
        state.Joined = Time.GetTicksMsec();
        GD.Print($"SERVER {DateTimeOffset.UtcNow:O} peer admitted; native preparation {state.Joined - preparingAt}ms; regions={Physics.RegionCount}; admitted={peers.Values.Count(p => p.Hero is not null && p.CloseAt == 0)}");
        Send(peer, new ServerMessage
        {
            Type = "welcome",
            Session = state.Session,
            Hero = heroId,
            Credential = credential,
            World = World.Id,
            Seed = World.Generator.Seed,
            DataHash = catalog.DataHash,
            Capacity = capacity,
            SaveStatus = "saved",
            SaveRevision = revision
        });
    }

    private void Act(int peer, PeerState state, ClientMessage m)
    {
        if (m.Type != "action" || m.Session != state.Session || m.Sequence != state.Sequence + 1)
        { Ack(peer, state, m.Sequence ?? 0, false, "Session or sequence rejected"); return; }
        state.Sequence++;
        if (!SessionProtocol.ValidAction(m)) { Ack(peer, state, state.Sequence, false, "Invalid action fields"); return; }
        if (m.Action == "leave")
        {
            GD.Print($"SERVER {DateTimeOffset.UtcNow:O} peer={peer} accepted leave sequence={state.Sequence}");
            Depart(state); Ack(peer, state, state.Sequence, true, null);
            state.CloseAt = Time.GetTicksMsec() + 10000; return; // Client closes after receiving its durable leave acknowledgement.
        }
        var id = state.Hero!;
        var accepted = m.Action switch
        {
            "move" => World.Move(id, new(m.X!.Value, m.Z!.Value, m.Sprint ?? false, m.Jump ?? false, m.JumpHeld ?? false, m.Vertical ?? 0)),
            "aim" => World.Aim(id, new(m.X!.Value, m.Y!.Value, m.Z!.Value)),
            "dodge" => World.Dodge(id, m.X!.Value, m.Z!.Value),
            "block" => World.Block(id, m.Pressed!.Value),
            "charge" => World.Charge(id, m.Pressed!.Value),
            "climb" => World.Climb(id, m.Pressed!.Value),
            "attack" => World.Attack(id),
            "special_attack" => World.Attack(id, true),
            "ability" => World.UseAbility(id, m.Target!),
            "pick_up" => World.Pickup(id, m.Target!),
            "free_captive" => World.FreeCaptive(id, m.Target!),
            "equip" => World.Equip(id, m.Index!.Value, m.Slot!),
            "unequip" => World.Unequip(id, m.Slot!),
            "spend_skill" => World.SpendSkill(id, m.Target!),
            "consume" => World.UseConsumable(id, m.Index!.Value),
            "cancel_consumable" => World.CancelConsumable(id),
            "recover" => World.Recover(id),
            "respec" => World.Respec(id),
            "buy" => World.Buy(id, m.Service!, m.Target!),
            "sell" => World.Sell(id, m.Service!, m.Index!.Value),
            "inn_propose" => World.ProposeSleep(id) is not null,
            "inn_accept" => World.ConsentSleep(id, m.Target!, true),
            "inn_refuse" or "inn_cancel" => World.ConsentSleep(id, m.Target!, false),
            "shop" or "save" => true,
            _ => false
        };
        state.LastInput = Time.GetTicksMsec();
        if (accepted && m.Action is not ("move" or "aim" or "block" or "charge" or "climb" or "dodge" or "attack" or "special_attack" or "ability" or "cancel_consumable" or "shop")) Save();
        var offers = m.Action == "shop" ? World.Shop(id, m.Service!).ToArray() : null;
        // Shop can generate authoritative daily stock; publish that lifecycle before replying.
        if (offers is not null) Save();
        Ack(peer, state, state.Sequence, accepted, accepted ? null : "Action rejected by authority", offers);
    }
    private void Ack(int peer, PeerState state, long sequence, bool accepted, string? diagnostic, ShopOffer[]? offers = null) =>
        Send(peer, new ServerMessage
        {
            Type = "ack",
            Session = state.Session,
            Sequence = sequence,
            Accepted = accepted,
            Diagnostic = diagnostic,
            SaveStatus = SaveStatus,
            SaveRevision = revision,
            Offers = offers
        });
    private void Reject(int peer, string diagnostic)
    {
        if (!peers.TryGetValue(peer, out var state) || state.CloseAt != 0) return;
        Send(peer, new ServerMessage { Type = "error", Diagnostic = diagnostic });
        GD.Print($"SERVER {DateTimeOffset.UtcNow:O} peer={peer} rejected: {diagnostic}; ready={state.Ready} snapshot={state.SnapshotSent} ack={state.SnapshotAck} snapshotAge={Time.GetTicksMsec() - state.SnapshotAt}ms");
        state.CloseAt = Time.GetTicksMsec() + 250;
    }
    private void Disconnect(int peer)
    {
        if (peers.Remove(peer, out var state) && !stopped) { GD.Print($"SERVER {DateTimeOffset.UtcNow:O} peer={peer} disconnected bound={state.Hero is not null}"); Depart(state); }
    }
    private void Depart(PeerState state)
    {
        if (state.Hero is not { } hero) return;
        World.SetConnected(hero, false); state.Hero = null; Save();
        GD.Print("SERVER peer departed; resident progress saved");
    }
    private void Save()
    {
        if (World.Heroes.Count == 0) return;
        store!.Save(World.CaptureCheckpoint()); revision++; savedElapsed = World.Elapsed; saveAt = World.Elapsed + 2; receiptCount = World.RewardReceipts.Count;
    }
    private void Send(int peer, ServerMessage message, bool snapshot = false)
    {
        var bytes = SessionProtocol.Bytes(message);
        if (bytes.Length > SessionProtocol.MaxOutputBytes) throw new IOException("Snapshot exceeds bounded transport limit");
        transport.SetTargetPeer(peer); transport.TransferChannel = snapshot ? 1 : 0;
        transport.TransferMode = MultiplayerPeer.TransferModeEnum.Reliable;
        var error = transport.PutPacket(bytes);
        if (error != Error.Ok) throw new IOException("ENet send failed: " + error);
        transport.Host.Flush();
    }
    private void SendSnapshot(int peer, PeerState state, ulong polledAt)
    {
        if (!state.Ready) return;
        if (state.SnapshotSent != state.SnapshotAck)
        {
            if (polledAt >= state.SnapshotAt && polledAt - state.SnapshotAt > 10000) Reject(peer, "Snapshot consumer timeout");
            return;
        }
        state.SnapshotSent++; state.SnapshotAt = Time.GetTicksMsec();
        GD.Print($"SERVER {DateTimeOffset.UtcNow:O} peer={peer} snapshot_sent={state.SnapshotSent}");
        var h = World.Heroes[state.Hero!]; var portable = h.Portable;
        var radius = (double)catalog.Generators.Design.Terrain.ZoneBlocks * (double)catalog.Generators.Design.Terrain.ViewZones;
        bool Near(Position p) => (h.Position - p).HorizontalLength <= radius;
        ActorState HeroState(Hero hero)
        {
            var p = hero.Portable; var size = World.Capsule(hero.Id);
            return new(hero.Id, hero.Position.ToList().ToArray(), hero.Facing.ToList().ToArray(), hero.Hp, hero.MaxHp, hero.Mp, hero.Stamina,
                hero.Connected, !hero.Alive, p.Race, p.State.ClassId, (int)p.State.Level, null, null, 0, p.Name, p.Appearance,
                p.State.Equipment.GetValueOrDefault("main-hand")?.Item.Subtype ?? "", p.State.Equipment.GetValueOrDefault("off-hand")?.Item.Subtype ?? "", size.Radius, size.Height, false, "F");
        }
        ActorState EnemyState(Enemy enemy)
        {
            var facing = enemy.Target is { } target && World.Heroes.TryGetValue(target, out var hero) ? (hero.Position - enemy.Position).Horizontal.Normalized : new Position(0, 0, 1);
            var size = World.Capsule(enemy.Id);
            return new(enemy.Id, enemy.Position.ToList().ToArray(), facing.ToList().ToArray(), enemy.Hp, enemy.MaxHp, 0, 0, true, !enemy.Alive,
                enemy.Species, enemy.Role.ToString().ToLowerInvariant(), enemy.Level, enemy.Target, enemy.Warning, enemy.WarningUntil,
                enemy.Species, null, "", "", size.Radius, size.Height, enemy.IsBoss, enemy.Hostility.ToString());
        }
        var actors = World.Heroes.Values.Where(hero => hero.Connected).Select(HeroState)
            .Concat(World.Enemies.Values.Where(e => Near(e.Position)).Select(EnemyState)).ToArray();
        var land = World.Generator.LandAt(h.Position);
        // ponytail: full interested-land snapshots, bounded to one in flight/8 MiB; use deltas if measured bandwidth requires them.
        var snapshot = new RuntimeSnapshot(World.Elapsed, World.Clock, World.Day, actors, portable,
            World.Sites.Values.Where(s => s.Land.X == land.X && s.Land.Z == land.Z).Select(s => new SiteState(s.Id, s.Cleared, s.Completed, s.Cycle, s.Geometry, World.SiteContents(s.Id))).ToArray(),
            World.Drops.Values.Where(d => Near(d.Position)).Select(d => new DropState(d.Id, d.Position.ToList().ToArray(), d.Coins, d.Item)).ToArray(),
            World.Projectiles.Where(p => Near(p.Position)).Select(p => new ShotState(p.Id, p.Position.ToList().ToArray(), p.Source, p.Magical)).ToArray(),
            World.Services(land.X, land.Z).Select(n => new ServiceNpcState(n.Id, n.Service, n.Position.ToList().ToArray())).ToArray(), World.PendingSleep, h.Blocking, h.Climbing, h.BlockPower, h.Stealth,
            catalog.Get<AbilitiesSource>("abilities").Entries.ToDictionary(a => a.Key, a => h.Cooldown(a.Key, World.Elapsed)));
        Send(peer, new ServerMessage
        {
            Type = "snapshot",
            Session = state.Session,
            Sequence = state.Sequence,
            SnapshotSequence = state.SnapshotSent,
            World = World.Id,
            Snapshot = snapshot,
            SaveRevision = revision,
            SaveStatus = SaveStatus
        }, true);
    }
    public void Stop()
    {
        if (stopped) return;
        try
        {
            if (started)
            {
                foreach (var id in World.Heroes.Keys) { World.Move(id, default); World.Block(id, false); World.Charge(id, false); World.Climb(id, false); World.SetConnected(id, false); }
                Save(); GD.Print(World.Heroes.Count == 0 ? "SERVER STOPPED no resident checkpoint yet" : "SERVER STOPPED saved world=" + World.Id);
            }
        }
        finally { stopped = true; Physics?.Clear(); transport?.Close(); store?.Dispose(); termination?.Dispose(); if (cancel is not null) Console.CancelKeyPress -= cancel; }
    }
    private void Fail(Exception ex)
    {
        // Publication can be uncertain after an IO error. Never retry or save the mutated world on failure.
        stopped = true;
        foreach (var peer in peers.Keys.ToArray())
            try { Send(peer, new ServerMessage { Type = "error", Diagnostic = "Server stopped: save/simulation failure; reload required", SaveStatus = "failed" }); } catch (IOException) { }
        Physics?.Clear(); transport?.Close(); store?.Dispose(); termination?.Dispose(); if (cancel is not null) Console.CancelKeyPress -= cancel;
        GD.PushError(ex.ToString()); GetTree().Quit(1);
    }
    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest) { try { Stop(); GetTree().Quit(); } catch (Exception ex) { Fail(ex); } }
    }
    public override void _ExitTree() { if (!stopped && store is not null) { try { Stop(); } catch (Exception ex) { GD.PushError(ex.ToString()); GetTree().Quit(1); } } }
}
