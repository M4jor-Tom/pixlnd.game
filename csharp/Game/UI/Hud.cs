using Godot;
using Pixlnd.Domain.Generated;
using Pixlnd.Domain.Simulation;

namespace Pixlnd.Game.UI;

public partial class Hud : CanvasLayer
{
    private Main game = null!;
    private Control root = null!;
    private Label status = null!, objectives = null!, prompt = null!, debug = null!;
    private Button goals = null!;
    private PanelContainer? panel;
    private VBoxContainer? body;
    private string service = "";
    private ItemList? list;
    private string[] selectionIds = [];
    private int debugLevel;
    public string Panel { get; private set; } = "";
    public bool Modal => Panel.Length > 0;
    public string Message { get; private set; } = "Explore the village. E talks to nearby services.";

    public void Setup(Main owner)
    {
        game = owner;
        root = new Control { LayoutMode = 0, MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); AddChild(root);
        var theme = new Theme(); theme.DefaultFontSize = 18; root.Theme = theme;
        status = LabelAt(new(24, 18), new(420, 160));
        objectives = LabelAt(new(835, 20), new(420, 210));
        prompt = LabelAt(new(24, 626), new(1180, 90));
        debug = LabelAt(new(24, 195), new(700, 80));
        goals = new Button { Text = "Goals / captives", Position = new(1010, 205), Size = new(240, 36) };
        goals.Pressed += () => { if (game.Hero is not null) Toggle("goals"); }; root.AddChild(goals);
        ShowCreation();
    }

    private Label LabelAt(Vector2 at, Vector2 size)
    {
        var label = new Label { Position = at, Size = size, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeColorOverride("font_shadow_color", Colors.Black); label.AddThemeConstantOverride("shadow_offset_x", 2); label.AddThemeConstantOverride("shadow_offset_y", 2);
        root.AddChild(label); return label;
    }
    private void Frame(string title)
    {
        if (panel is not null) { root.RemoveChild(panel); panel.QueueFree(); }
        panel = new PanelContainer { Position = new(270, 120), Size = new(740, 485) };
        root.AddChild(panel);
        var margin = new MarginContainer();
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride("margin_" + side, 18);
        panel.AddChild(margin);
        body = new VBoxContainer(); margin.AddChild(body);
        var heading = new Label { Text = title }; heading.AddThemeFontSizeOverride("font_size", 26); body.AddChild(heading);
    }
    private Button Button(string text, Action action, Node? parent = null)
    {
        var button = new Button { Text = text, CustomMinimumSize = new(0, 34) }; button.Pressed += action; (parent ?? body!).AddChild(button); return button;
    }
    private static OptionButton Options(IEnumerable<string> values)
    {
        var options = new OptionButton(); foreach (var value in values) options.AddItem(value); return options;
    }
    private void Field(string name, Control input)
    {
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = name, CustomMinimumSize = new(110, 0) });
        input.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; row.AddChild(input); body!.AddChild(row);
    }

    public void ShowCreation()
    {
        goals.Visible = false;
        Panel = "creation"; Input.MouseMode = Input.MouseModeEnum.Visible;
        Frame("PIXLND · Expedition");
        body!.AddChild(new Label { Text = "Native preview — new hero / seeded world\nTransport and durable saves are separate pending stages." });
        var races = game.Catalog.Get<RacesSource>("races").Entries.Where(e => e.Value.Playable).Select(e => e.Key).ToArray();
        var classes = game.Catalog.Get<ClassesSource>("classes").Entries.Select(e => e.Key).ToArray();
        var race = Options(races); Field("Race", race);
        var cls = Options(classes); Field("Class", cls);
        var gender = Options(["male", "female"]); Field("Gender", gender);
        var name = new LineEdit { Text = "Adventurer", PlaceholderText = "Name (2–16 printable ASCII)", MaxLength = 16 }; Field("Name", name);
        var seed = new LineEdit { Text = game.Design.Terrain.SeedDefault.ToString(), PlaceholderText = "World seed (signed 64-bit integer)" }; Field("World seed", seed);
        var hair = new ColorPickerButton { Color = new("63402b"), Text = "Hair colour" }; Field("Hair RGB", hair);
        var error = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart }; body.AddChild(error);
        Button("Create and explore", () =>
        {
            if (!long.TryParse(seed.Text, out var value)) { error.Text = "Enter a signed 64-bit seed."; return; }
            try
            {
                var appearance = new Appearance { Id = "appearance-native", HairRgb = new([new((int)(hair.Color.R * 255)), new((int)(hair.Color.G * 255)), new((int)(hair.Color.B * 255))]) };
                game.Start(value, races[race.Selected], classes[cls.Selected], name.Text, gender.Selected == 0 ? Gender.Male : Gender.Female, appearance);
            }
            catch (Exception ex) { error.Text = ex.Message; }
        });
        Button("Quit", () => game.GetTree().Quit());
    }

    public void Toggle(string name)
    {
        if (Panel == "creation") return;
        if (Panel.Length > 0)
        {
            Close(); return;
        }
        game.Controls!.Clear(stopMovement: name != "map");
        Panel = name; Input.MouseMode = Input.MouseModeEnum.Visible;
        RefreshPanel();
    }
    public void Close()
    {
        if (panel is not null) { root.RemoveChild(panel); panel.QueueFree(); panel = null; }
        Panel = ""; game.Controls?.Clear(); Input.MouseMode = Input.MouseModeEnum.Captured;
    }
    public void StartSession()
    {
        Message = "Explore the village. E talks to nearby services.";
        goals.Visible = true;
        Close();
    }

    public void OpenService(string kind)
    {
        service = kind; Toggle("shop");
    }
    public void Result(bool accepted, string operation)
    {
        Message = accepted ? operation + ": accepted" : operation + ": unavailable (range, resources, slot or prerequisite)";
    }
    public void CycleDebug() => debugLevel = (debugLevel + 1) % 3;

    private void RefreshPanel()
    {
        Frame(Panel == "shop" ? service.Replace('-', ' ') : Panel.ToUpperInvariant());
        switch (Panel)
        {
            case "inventory": Inventory(); break;
            case "skills": Skills(); break;
            case "shop": Service(); break;
            case "goals": Goals(); break;
            case "map":
                body!.AddChild(new Label { Text = "World boundary + your position only. No travel or exploration reveal.\nTime and committed movement continue; close with M or Escape." });
                var map = new BoundaryOverview { Game = game, CustomMinimumSize = new(650, 310) }; body.AddChild(map); break;
            case "help":
                body!.AddChild(new Label { Text = "WASD: camera-relative movement · Shift: sprint · Space: jump / swim up\nMouse: look · Wheel: zoom (zero = first person)\nM1: basic · M2: special hold/release + eligible block · M3: moving dodge\n1–4 / R: purchased class skills · Q: selected quick consumable\nE: nearby service → ground item → detach / grab climb\nB: inventory · X: skills · M: boundary overview · F3: profiling\n\nExplore outside town. Enemies telegraph attacks in orange.\nDefeat camp guards; clear rescues then use the explicit Free captive button.\nPick up shared loot, equip eligible items and invest earned points.\nAt the inn recover HP and set respawn; sleep needs explicit consent.\nPanels are LIVE: damage, AI and timers continue.\nDeath keeps possessions and XP; wait to respawn.\n\nNative preview: exit does not save. Networking/disk store pending.", AutowrapMode = TextServer.AutowrapMode.WordSmart }); break;
            default:
                body!.AddChild(new Label { Text = "World continues while this menu is open.\nNative preview: no disk persistence or network host in this stage." });
                Button("Help", () => { Panel = "help"; RefreshPanel(); });
                Button("Quit (unsaved native preview)", () => game.GetTree().Quit()); break;
        }
        Button("Close", Close);
    }
    private ItemList List()
    {
        list = new ItemList { CustomMinimumSize = new(680, 230), SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        body!.AddChild(list); return list;
    }
    private int Selected() => list is { } entries && entries.GetSelectedItems().Length > 0 ? entries.GetSelectedItems()[0] : -1;
    private static string ItemText(SavedItem item) => $"{item.Count}× {item.Subtype} · power {item.Level} · rarity {item.Rarity} · {item.Material}";
    private void Inventory()
    {
        var hero = game.Hero!; var portable = hero.Portable;
        body!.AddChild(new Label { Text = $"Coins: {portable.State.Coins} · Level {portable.State.Level} · Power {Rules.Power((int)portable.State.Level)}\nEquipped: {string.Join(", ", portable.State.Equipment.Select(e => e.Key + "=" + e.Value.Item.Subtype))}", AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var entries = List(); foreach (var item in portable.State.Bag) entries.AddItem(ItemText(item));
        var slots = game.Catalog.Get<EquipmentSlotsSource>("equipment-slots").Slots.Where(s => s.Accepts.Count > 0).Select(s => s.Id).ToArray();
        var slot = Options(slots); slot.Select(Array.IndexOf(slots, "main-hand")); body.AddChild(slot);
        var actions = new HBoxContainer(); body.AddChild(actions);
        Button("Equip in selected slot", () => Transaction(() => game.World!.Equip(hero.Id, Selected(), slots[slot.Selected]), "Equip"), actions);
        Button("Use", () => Transaction(() => game.World!.UseConsumable(hero.Id, Selected()), "Use"), actions);
        Button("Quick select", () => { if (Selected() >= 0) { game.Controls!.QuickBagIndex = Selected(); Message = "Quick item selected"; } }, actions);
        Button("Unequip slot", () => Transaction(() => game.World!.Unequip(hero.Id, slots[slot.Selected]), "Unequip"));
    }
    private void Transaction(Func<bool> operation, string description)
    {
        Result(operation(), description); RefreshPanel();
    }
    private void Skills()
    {
        var hero = game.Hero!;
        body!.AddChild(new Label { Text = $"Banked points: {hero.Portable.State.Banked} · Select, then Spend (not Activate)." });
        var entries = List(); var skills = game.Controls!.Skills(); selectionIds = skills.Select(s => s.Id).ToArray();
        foreach (var (id, row) in skills) entries.AddItem($"{row.Name} · {hero.Points(id)} points");
        Button("Spend one point", () => { var index = Selected(); if (index >= 0) Transaction(() => game.World!.SpendSkill(hero.Id, selectionIds[index]), "Spend point"); });
    }
    private void Goals()
    {
        var scroll = new ScrollContainer { CustomMinimumSize = new(680, 330) }; body!.AddChild(scroll);
        var rows = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; scroll.AddChild(rows);
        foreach (var site in game.World!.Sites.Values.OrderBy(s => (new Position(s.Geometry.Entry[0], s.Geometry.Floor, s.Geometry.Entry[1]) - game.Hero!.Position).Length))
        {
            var layout = site.Geometry; var delta = new Position(layout.Entry[0], layout.Floor, layout.Entry[1]) - game.Hero!.Position;
            rows.AddChild(new Label { Text = $"{site.Id} · {layout.Family} · {(site.Completed ? "complete" : site.Cleared ? "guards defeated" : "guards remain")}\n{delta.HorizontalLength:0} blocks · east {delta.X:0}, south {delta.Z:0}" });
            if (layout.Family == SavedSiteFamily.Supplier)
                Button("Free captive (when nearby, after guards)", () => Transaction(() => game.World.FreeCaptive(game.Hero.Id, site.Id), "Free captive"), rows);
        }
    }

    private void Service()
    {
        var world = game.World!; var hero = game.Hero!;
        if (service == "inn")
        {
            body!.AddChild(new Label { Text = "Recover fully and set respawn here.\nSleep is charged only after all connected heroes explicitly accept." });
            Button("Recover / set respawn", () => Result(world.Recover(hero.Id), "Recover"));
            Button("Propose sleep", () => Result(world.ProposeSleep(hero.Id) is not null, "Propose sleep"));
            Button("Accept sleep", () => Result(world.PendingSleep is { } p && world.ConsentSleep(hero.Id, p.Id, true), "Consent"));
            Button("Decline / cancel sleep", () => Result(world.PendingSleep is { } p && world.ConsentSleep(hero.Id, p.Id, false), "Decline"));
        }
        else if (service == "class-trainer")
        {
            body!.AddChild(new Label { Text = $"Respec fee: {game.Settlement.Trainer.RespecFeePerLevel * hero.Portable.State.Level} coins.\nPoints return to your bank." });
            Button("Respec", () => Result(world.Respec(hero.Id), "Respec"));
        }
        else
        {
            var offers = world.Shop(hero.Id, service); selectionIds = offers.Select(o => o.Id).ToArray();
            body!.AddChild(new Label { Text = $"Coins: {hero.Portable.State.Coins} · Remaining shared stock" });
            var entries = List(); foreach (var offer in offers) entries.AddItem(ItemText(offer.Item) + $" · {offer.Price} coins");
            Button("Buy selected", () => { var index = Selected(); if (index >= 0) Transaction(() => world.Buy(hero.Id, service, selectionIds[index]), "Buy"); });
            var bag = new OptionButton(); foreach (var item in hero.Portable.State.Bag) bag.AddItem(ItemText(item)); body.AddChild(bag);
            Button("Sell selected bag entry", () => Transaction(() => world.Sell(hero.Id, service, bag.Selected), "Sell"));
        }
    }

    public void UpdateHud()
    {
        if (game.Hero is not { } hero || game.World is not { } world) return;
        var portable = hero.Portable; var at = world.Generator.LandAt(hero.Position);
        var villageName = world.EnsureLand(at.X, at.Z).VillageName;
        status.Text = $"{portable.Name} · {portable.Race} {portable.State.ClassId}/{portable.State.Spec}\nLevel {portable.State.Level} · XP {portable.State.Xp}/{Rules.XpToNext((int)portable.State.Level)} · {portable.State.Coins} coins\nHP {Bar(hero.Hp, hero.MaxHp)} {hero.Hp:0}/{hero.MaxHp:0}\nMP {Bar(hero.Mp, (double)game.Design.Resources.Mp.Max)} {hero.Mp:0}\nStamina {Bar(hero.Stamina, (double)game.Design.Movement.Stamina.Max)} {hero.Stamina:0}\n{villageName} · Day {world.Day} {world.Clock / game.Design.Time.DayS * 24:00.0}h";
        objectives.Text = (game.TestGroup == "combat" ? "ARRANGED NATIVE TEST FIXTURE\n" : "") + $"EXPEDITION\n{world.Sites.Values.Count(s => s.Completed)} / {world.Sites.Count} sites complete\n{world.Enemies.Values.Count(e => e.Alive && e.SiteId.Length > 0)} site enemies remain\nExplore: ruins · daily camp · four rescues\nSuppliers unlocked: {world.SupplierCeiling(at.X, at.Z)}/4";
        prompt.Text = $"{(hero.Alive ? Message : "Defeated — respawning, possessions and XP retained")}\nM1 Basic · M2 Special/Block · 1–4 Skills · Q Item · E Interact · B Bag · X Skills · F1 Help\n{string.Join("  ", Enumerable.Range(1, 4).Select(s => $"{s}: {game.Controls!.SkillId(s) ?? "—"}"))}";
        debug.Text = debugLevel == 0 ? "" : $"FPS {Engine.GetFramesPerSecond()} · frame {Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000:0.0}ms · zones {game.Terrain!.ZoneCount}\n{(debugLevel == 2 ? OS.GetName() + " · " + RenderingServer.GetVideoAdapterName() + " · logical " + hero.Position : "F3: full profiling")}";
    }
    private static string Bar(double value, double maximum) => new string('▰', Math.Clamp((int)(value / maximum * 10), 0, 10)).PadRight(10, '▱');
}
