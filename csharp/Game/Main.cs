using Godot;
using Pixlnd.Domain;
using Pixlnd.Domain.Generated;
using Pixlnd.Domain.Simulation;
using Pixlnd.Game.Entities;
using Pixlnd.Game.Meta;
using Pixlnd.Game.Tests;
using Pixlnd.Game.UI;
using Pixlnd.Game.World;

namespace Pixlnd.Game;

public partial class Main : Node3D
{
    public Catalog Catalog { get; private set; } = null!;
    public GeneratorDesign Design { get; private set; } = null!;
    public GeneratorDesignSettlement Settlement { get; private set; } = null!;
    public Expedition? World { get; private set; }
    public Hero? Hero { get; private set; }
    public Coordinates Coordinates { get; } = new();
    public WorldView? Terrain { get; private set; }
    public NativePhysics? Physics { get; private set; }
    public OrbitCamera? Camera { get; private set; }
    public InputAdapter? Controls { get; private set; }
    public Hud? Hud { get; private set; }
    public RemotePlay? Play { get; private set; }
    private Node3D? session;
    private readonly Dictionary<string, ActorView> actors = [];
    private readonly Dictionary<string, Node3D> objects = [];
    private readonly Dictionary<string, Node3D> projectiles = [];
    private readonly Dictionary<string, SavedSiteLayout> layouts = [];
    private double uiAt;
    private bool focus = true;
    private string test = "";
    public string TestGroup => test;
    public string EvidenceDirectory { get; private set; } = "";
    public bool Running { get; set; } = true;

    public override void _Ready()
    {
        try
        {
            var args = OS.GetCmdlineUserArgs();
            test = args.FirstOrDefault(a => a.StartsWith("--test=", StringComparison.Ordinal))?[7..] ?? "";
            if (test == "windowed" && DisplayServer.GetName() == "headless") throw new InvalidOperationException("--test=windowed requires a rendering display; headless cannot produce capture evidence");
            EvidenceDirectory = args.FirstOrDefault(a => a.StartsWith("--save-dir=", StringComparison.Ordinal))?[11..] ?? "";
            if (test.Length > 0 && (!Path.IsPathFullyQualified(EvidenceDirectory) || !Directory.Exists(EvidenceDirectory))) throw new ArgumentException("Native tests require an existing absolute isolated --save-dir");
            var data = args.FirstOrDefault(a => a.StartsWith("--catalog-dir=", StringComparison.Ordinal))?[14..] ?? Path.Combine(AppContext.BaseDirectory, "Data");
            Catalog = Catalog.LoadDirectory(data); Design = Catalog.Generators.Design;
            Engine.PhysicsTicksPerSecond = (int)Design.FrameBudget.PhysicsHz;
            Engine.MaxPhysicsStepsPerFrame = (int)Design.FrameBudget.MaxCatchUpSteps;
            Settlement = Catalog.ReadBound<GeneratorDesignSettlement>("generator-design-settlement", Design.Settlement.GetRawText());
            if (args.Contains("--server"))
            {
                var server = new ServerSession(); AddChild(server); server.Start(Catalog, args); return;
            }
            if (args.Any(a => a.StartsWith("--coop-client=", StringComparison.Ordinal)))
            {
                _ = CoopScenario.Run(this, args); return;
            }
            if (test == "protocol") { SessionProtocolChecks.Run(); GetTree().Quit(); return; }
            if (test == "server-physics") { _ = ServerPhysicsSceneChecks.Run(this); return; }
            var environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new("7ba8ca"), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new("c6d9eb"), AmbientLightEnergy = 0.3f, TonemapMode = Godot.Environment.ToneMapper.Linear };
            AddChild(new WorldEnvironment { Environment = environment });
            AddChild(new DirectionalLight3D { RotationDegrees = new(-55, -35, 0), LightColor = new("fff0cd"), LightEnergy = 0.7f, ShadowEnabled = true, DirectionalShadowMaxDistance = 150 });
            if (test.Length == 0)
            {
                Play = new RemotePlay(); AddChild(Play); Play.Setup(this, args);
                if (args.Any(a => a.StartsWith("--interactive-client=", StringComparison.Ordinal))) _ = InteractiveClientChecks.Run(this, args);
                return;
            }
            if (test == "client-profiles") { ClientProfileChecks.Run(this, EvidenceDirectory); GetTree().Quit(); return; }
            Hud = new Hud(); AddChild(Hud); Hud.Setup(this);
            if (test.Length > 0)
            {
                if (test != "creation") Start((long)Design.Terrain.SeedDefault, "human", "warrior", "Native");
                CallDeferred(MethodName.RunChecks);
            }
        }
        catch (Exception ex) { Fail(ex); }
    }

    public void Start(long seed, string race, string cls, string name, Gender gender = Gender.Male, Appearance? appearance = null)
    {
        var simulation = new Expedition(Catalog, seed);
        var hero = simulation.CreateHero("native-hero", race, cls, name, gender, appearance);
        Install(simulation, hero.Id);
    }

    public void Install(Expedition simulation, string heroId)
    {
        if (session is not null) { RemoveChild(session); session.QueueFree(); }
        actors.Clear(); objects.Clear(); projectiles.Clear(); layouts.Clear(); uiAt = 0;
        World = simulation; Hero = simulation.Heroes[heroId]; simulation.SetConnected(heroId, true);
        Coordinates.Origin = new(Math.Floor(Hero.Position.X / (double)Design.Terrain.ZoneBlocks) * (double)Design.Terrain.ZoneBlocks, 0, Math.Floor(Hero.Position.Z / (double)Design.Terrain.ZoneBlocks) * (double)Design.Terrain.ZoneBlocks);
        session = new Node3D(); AddChild(session);
        Terrain = new WorldView(); session.AddChild(Terrain); Terrain.Setup(simulation, Coordinates, Design); Terrain.Stream(Hero.Position, true);
        Physics = new NativePhysics(); session.AddChild(Physics); Physics.Setup(simulation, Coordinates, Design.Movement.StepUp, Design.Spawns.Ai.SimRadius); Physics.Synchronize();
        Camera = new OrbitCamera(); session.AddChild(Camera); Camera.Setup(Design.Camera, Coordinates);
        Controls = new(this); Hud!.StartSession();
        UpdateViews(); Hud.UpdateHud(); Camera.Follow(Hero, simulation.Capsule(heroId).Height, Physics);
        GD.Print($"Native expedition ready: seed {simulation.Generator.Seed}; {Catalog.SourceNames.Count} admitted source roots; {simulation.Enemies.Count} site enemies");
    }

    public override void _PhysicsProcess(double delta)
    {
        if (World is not { } world || Hero is not { } hero || !Running) return;
        try
        {
            if (focus) Controls!.Tick();
            world.Advance(Math.Min(delta, 1));
            if ((hero.Position - Coordinates.Origin).HorizontalLength > 1024)
                Coordinates.Origin = new(Math.Floor(hero.Position.X / (double)Design.Terrain.ZoneBlocks) * (double)Design.Terrain.ZoneBlocks, 0, Math.Floor(hero.Position.Z / (double)Design.Terrain.ZoneBlocks) * (double)Design.Terrain.ZoneBlocks);
            Terrain!.Stream(hero.Position); Physics!.Synchronize();
            UpdateViews(); Camera!.Follow(hero, world.Capsule(hero.Id).Height, Physics);
            if (world.Elapsed >= uiAt) { Hud!.UpdateHud(); uiAt = world.Elapsed + 0.1; }
        }
        catch (Exception ex) { Fail(ex); }
    }

    private void UpdateViews()
    {
        var world = World!;
        var viewRadius = (int)Design.Terrain.ViewZones * (int)Design.Terrain.ZoneBlocks;
        foreach (var hero in world.Heroes.Values)
        {
            var portable = hero.Portable;
            var rgb = portable.Appearance.HairRgb.Value;
            Color? hair = rgb is { Count: 3 } ? new Color((float)rgb[0] / 255, (float)rgb[1] / 255, (float)rgb[2] / 255) : null;
            var view = Actor(hero.Id, world.Capsule(hero.Id).Height, Skin(portable.Race), new("347aaf"), portable.State.Equipment.GetValueOrDefault("main-hand")?.Item.Subtype ?? "", portable.Name, hair);
            view.UpdateActor(Coordinates.Native(hero.Position), hero.Facing, hero.Hp, hero.MaxHp, portable.Name, hero.StunUntil > world.Elapsed ? "stunned" : null, world.Elapsed, hero.Alive && (hero.Id != Hero!.Id || Camera!.Distance > 0));
        }
        foreach (var enemy in world.Enemies.Values)
        {
            if ((enemy.Position - Hero!.Position).HorizontalLength > viewRadius) { if (actors.Remove(enemy.Id, out var hidden)) hidden.QueueFree(); continue; }
            var title = $"{enemy.Species}{(enemy.IsBoss ? " ★" : "")} L{enemy.Level} {enemy.Role}";
            var view = Actor(enemy.Id, world.EnemyHeight(enemy), enemy.Species == "skeleton" ? new("d6d3bd") : new("b99562"), enemy.Hostility == SavedHostility.H ? new("793b45") : new("4f8d62"), enemy.Role == SavedRole.Melee ? "sword" : enemy.Role == SavedRole.Ranged ? "bow" : "staff", title);
            var direction = enemy.Target is { } target && world.Heroes.TryGetValue(target, out var h) ? h.Position - enemy.Position : new Position(0, 0, -1);
            view.UpdateActor(Coordinates.Native(enemy.Position), direction, enemy.Hp, enemy.MaxHp, title, enemy.Warning, world.Elapsed, enemy.Alive);
        }
        var current = new HashSet<string>();
        foreach (var drop in world.Drops.Values)
        {
            if ((drop.Position - Hero!.Position).HorizontalLength > viewRadius) continue;
            current.Add(drop.Id);
            Object(drop.Id, drop.Position, new(0.35f, 0.35f, 0.35f), drop.Coins > 0 ? new("f2cb51") : new("65d6e6"), drop.Item?.Subtype ?? $"{drop.Coins} coins", false);
        }
        foreach (var site in world.Sites.Values)
        {
            var trapIndex = 0;
            foreach (var content in world.ContentObjects.Where(o => o.Id.StartsWith(site.Id + "/", StringComparison.Ordinal)))
            {
                var phase = content.Kind == "spikes" ? world.GetTrapPhase(site.Id, trapIndex++) : TrapPhase.Idle;
                if ((content.Position - Hero!.Position).HorizontalLength > viewRadius) continue;
                if (!world.ContentVisible(site.Id, content.Id)) continue;
                current.Add(content.Id);
                var tint = content.Kind == "rubble" ? new Color("797779") : content.Kind != "spikes" ? new Color("a17952") : phase == TrapPhase.Warning ? new Color("f6cf60") : phase == TrapPhase.Active ? new Color("dd4537") : new Color("747b86");
                Object(content.Id, content.Position, new((float)content.Width, content.Kind == "spikes" ? 0.2f : (float)content.Width, (float)content.Depth), tint, content.Kind, content.Kind != "spikes");
            }
            if (!layouts.TryGetValue(site.Id, out var layout)) { layout = site.Geometry; layouts.Add(site.Id, layout); }
            if (layout.Captive.Value is { } captive && !site.Completed)
            {
                var at = Pixlnd.Domain.Simulation.Position.From(captive.EnumerateArray().Select(v => v.GetDouble()).ToArray()); var id = site.Id + "/captive";
                if ((at - Hero!.Position).HorizontalLength > viewRadius) continue;
                current.Add(id); Object(id, at, new(0.6f, 1.5f, 0.6f), new("ddbe68"), site.Cleared ? "Captive — use Free captive in goals" : "Captive — defeat guards", false);
            }
        }
        foreach (var id in objects.Keys.Where(id => !current.Contains(id)).ToArray()) { objects[id].QueueFree(); objects.Remove(id); }
        var shots = world.Projectiles;
        foreach (var p in shots)
        {
            if (!projectiles.TryGetValue(p.Id, out var node))
            {
                node = WorldView.Box(new(0.14f, 0.14f, p.Magical ? 0.2f : 0.65f), Vector3.Zero, p.Magical ? new("ff9f4b") : new("a8d7dc"), false);
                session!.AddChild(node); projectiles.Add(p.Id, node);
            }
            node.Position = Coordinates.Native(p.Position);
        }
        foreach (var id in projectiles.Keys.Where(id => !shots.Any(s => s.Id == id)).ToArray()) { projectiles[id].QueueFree(); projectiles.Remove(id); }
    }
    private ActorView Actor(string id, double height, Color skin, Color coat, string weapon, string title, Color? hair = null)
    {
        if (actors.TryGetValue(id, out var view)) { view.Equip(weapon); return view; }
        view = new(); session!.AddChild(view); view.Build(height, skin, coat, weapon, title, Design.Feel, hair); actors.Add(id, view); return view;
    }
    private void Object(string id, Position at, Vector3 size, Color color, string title, bool solid)
    {
        if (!objects.TryGetValue(id, out var node))
        {
            node = WorldView.Box(size, new(0, size.Y / 2, 0), color, solid);
            node.AddChild(WorldView.Sign(title, size.Y + 0.35f, Colors.White)); session!.AddChild(node); objects.Add(id, node);
        }
        var position = Coordinates.Native(at);
        if (node.Position != position) node.Position = position;
        var material = (StandardMaterial3D)node.GetChild<MeshInstance3D>(0).MaterialOverride;
        if (material.AlbedoColor != color) material.AlbedoColor = color;
    }
    private static Color Skin(string race) => race switch { "goblin" or "orc" => new("80b969"), "frogman" => new("70baac"), "lizardman" => new("bfa16c"), "undead" => new("dedaca"), _ => new("e2bc94") };
    public void Swing(string id) { if (actors.TryGetValue(id, out var view)) view.Swing(World!.Elapsed); }
    public override void _Input(InputEvent input) { if (focus && Controls?.Handle(input) == true) GetViewport().SetInputAsHandled(); }
    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut) { focus = false; Controls?.Clear(); Input.MouseMode = Input.MouseModeEnum.Visible; }
        else if (what == NotificationApplicationFocusIn) { focus = true; if (Hud is { Modal: false }) Input.MouseMode = Input.MouseModeEnum.Captured; }
    }
    public async Task Frames(int count)
    {
        for (var i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }
    public async Task Capture(string filename)
    {
        if (DisplayServer.GetName() == "headless") throw new InvalidOperationException("Viewport capture requires a rendering display");
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var error = GetViewport().GetTexture().GetImage().SavePng(Path.Combine(EvidenceDirectory, filename));
        if (error != Error.Ok) throw new IOException("Viewport capture failed: " + error);
    }

    public async void RunChecks()
    {
        try
        {
            await Frames(3);
            if (test is "world" or "windowed") await WorldSceneChecks.Run(this);
            if (test is "controls" or "windowed") await InputSceneChecks.Run(this);
            if (test == "combat") await CombatSceneChecks.Run(this);
            if (test == "creation") await CreationSceneChecks.Run(this);
            if (test == "geography") await GeographySceneChecks.Run(this);
            if (test is not ("world" or "controls" or "combat" or "windowed" or "creation" or "geography")) throw new ArgumentException("Unknown native test " + test);
            if (test == "windowed")
            {
                await ToSignal(GetTree().CreateTimer(2, true, false, true), Godot.Timer.SignalName.Timeout);
                GD.Print($"OBSERVATION post-stream native FPS {Engine.GetFramesPerSecond()}; physics {Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000:0.00}ms");
            }
            var headless = DisplayServer.GetName().Equals("headless", StringComparison.Ordinal);
            if (test == "windowed" && headless) throw new InvalidOperationException("--test=windowed requires a rendering display; headless cannot produce capture evidence");
            if (!headless) await Capture("native-" + test + ".png");
            GD.Print("PASS native " + test); GetTree().Quit();
        }
        catch (Exception ex) { Fail(ex); }
    }
    private void Fail(Exception ex) { GD.PushError(ex.ToString()); GetTree().Quit(1); }
}
