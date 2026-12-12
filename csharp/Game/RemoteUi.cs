using Godot;
using Pixlnd.Domain.Generated;
using Pixlnd.Domain.Simulation;
using Pixlnd.Game.Meta;
using Pixlnd.Game.UI;

namespace Pixlnd.Game;

public partial class RemotePlay
{
    private Control ui = null!;
    private Label status = null!, party = null!, prompt = null!, panelStatus = null!;
    private Button goalsButton = null!;
    private PanelContainer? panel;
    private VBoxContainer body = null!;
    private ItemList? list;
    private string service = "", panelVersion = "";
    private ShopOffer[] shopOffers = [];
    private int debugLevel;
    private string framedPanel = "";
    private string? selectedRow;
    private string?[] selectedOptions = [];
    public (double Minimum, double Maximum, Position Position)? MapState => geography is null || Own is null ? null : (geography.Generator.Minimum, geography.Generator.Maximum, Pixlnd.Domain.Simulation.Position.From(Own.Position));
    private void BuildUi()
    {
        var layer = new CanvasLayer(); AddChild(layer);
        ui = new Control { MouseFilter = Control.MouseFilterEnum.Ignore }; ui.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); layer.AddChild(ui);
        ui.Theme = new Theme { DefaultFontSize = 17 };
        status = Label(new(20, 15), new(810, 160)); party = Label(new(850, 15), new(410, 220)); prompt = Label(new(20, 630), new(1240, 85));
        goalsButton = new Button { Text = "Goals / captives", Position = new(1040, 215), Size = new(220, 32), Visible = false }; goalsButton.Pressed += () => { if (initialized) Toggle("goals"); }; ui.AddChild(goalsButton);
    }
    private Label Label(Vector2 position, Vector2 size)
    {
        var label = new Label { Position = position, Size = size, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeColorOverride("font_shadow_color", Colors.Black); label.AddThemeConstantOverride("shadow_offset_x", 2); label.AddThemeConstantOverride("shadow_offset_y", 2); ui.AddChild(label); return label;
    }
    private void Frame(string title)
    {
        selectedOptions = framedPanel == Panel && panel is not null ? panel.FindChildren("*", "OptionButton", true, false).OfType<OptionButton>().Select(o => o.Selected >= 0 ? o.GetItemText(o.Selected) : null).ToArray() : [];
        selectedRow = framedPanel == Panel && list is not null && Selected() >= 0 ? list.GetItemText(Selected()) : null;
        framedPanel = Panel;
        if (panel is not null) { ui.RemoveChild(panel); panel.QueueFree(); }
        list = null;
        panel = new PanelContainer { Position = new(250, 180), Size = new(780, 410) };
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new("172333") }); ui.AddChild(panel);
        var margin = new MarginContainer(); foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride("margin_" + side, 14); panel.AddChild(margin);
        var scroll = new ScrollContainer { CustomMinimumSize = new(740, 370) }; margin.AddChild(scroll);
        body = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; scroll.AddChild(body);
        body.AddChild(new Label { Text = title }); panelStatus = new Label { Text = Message, AutowrapMode = TextServer.AutowrapMode.WordSmart }; body.AddChild(panelStatus);
    }
    private Button Button(string text, Action action, Node? parent = null)
    {
        var button = new Button { Text = text, CustomMinimumSize = new(0, 32) };
        button.Pressed += () => { try { action(); } catch (Exception ex) { Message = ex.Message; panelStatus.Text = Message; } };
        (parent ?? body).AddChild(button); return button;
    }
    private static OptionButton Options(IEnumerable<string> values) { var option = new OptionButton(); foreach (var value in values) option.AddItem(value); return option; }
    private void Field(string title, Control control)
    {
        var row = new HBoxContainer(); row.AddChild(new Label { Text = title, CustomMinimumSize = new(150, 0) }); control.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; row.AddChild(control); body.AddChild(row);
    }
    private void Text(string text) => body.AddChild(new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart });
    private void ShowLauncher()
    {
        try { Profiles ??= new(profileRoot); BuildLauncher(); }
        catch (Exception ex) { Error("Cannot load private reconnect profiles: " + ex.Message); }
    }
    private void BuildLauncher()
    {
        Panel = "launch"; Input.MouseMode = Input.MouseModeEnum.Visible; status.Text = "PIXLND · Dedicated expedition"; party.Text = ""; prompt.Text = "";
        Frame("Create / Solo / Host / Join / Resume");
        Text("Solo and Host launch a separate persistent server. Host ends when its owner leaves.\nUse a trusted LAN or secure tunnel only; ENet is not encrypted. Never expose bare credentials publicly.");
        var host = new LineEdit { Text = Host }; Field("Join address / DNS", host);
        var port = new SpinBox { MinValue = 1, MaxValue = 65535, Value = Port }; Field("UDP port", port);
        var worldName = new LineEdit { Text = "world-one", MaxLength = 48 }; Field("Local world folder", worldName);
        var listen = new LineEdit { Text = "127.0.0.1" }; Field("Host bind address", listen);
        Text("Host: choose your trusted interface address (or *); Solo always binds loopback.");
        var seed = new LineEdit { Text = Game.Design.Terrain.SeedDefault.ToString() }; Field("New world seed", seed);
        var races = Game.Catalog.Get<RacesSource>("races").Entries.Where(e => e.Value.Playable).Select(e => e.Key).ToArray();
        var classes = Game.Catalog.Get<ClassesSource>("classes").Entries.Select(e => e.Key).ToArray();
        var race = Options(races); Field("New hero race", race); var cls = Options(classes); Field("Class", cls);
        var gender = Options(["male", "female"]); Field("Gender", gender);
        var name = new LineEdit { Text = "Adventurer", MaxLength = 16 }; Field("Name (ASCII 2–16)", name);
        var hair = new ColorPickerButton { Color = new("63402b"), Text = "Hair RGB" }; Field("Hair", hair);
        ClientMessage Creation() => new() { Type = "hello", Protocol = SessionProtocol.Version, DataHash = Game.Catalog.DataHash, Race = races[race.Selected], ClassId = classes[cls.Selected], Name = name.Text, Gender = gender.Selected == 0 ? Gender.Male : Gender.Female, HairRgb = [(int)(hair.Color.R * 255), (int)(hair.Color.G * 255), (int)(hair.Color.B * 255)] };
        var actions = new HBoxContainer(); body.AddChild(actions);
        Button("Solo · NEW hero", () => Launch(false, worldName.Text, listen.Text, (int)port.Value, long.Parse(seed.Text), Creation()), actions);
        Button("Host · NEW hero", () => Launch(true, worldName.Text, listen.Text, (int)port.Value, long.Parse(seed.Text), Creation()), actions);
        Button("Join · NEW hero", () => Connect(host.Text, (int)port.Value, Creation()), actions);
        var profiles = Profiles.Load();
        Text("Resume selects the exact saved endpoint + world + hero. New hero never replaces an existing hero.\nBack up the private profiles directory with the world; losing a capability loses reconnect access.");
        if (profiles.Length > 0)
        {
            var saved = Options(profiles.Select(p => $"{p.Name} · {p.Host}:{p.Port} · world {p.World[..Math.Min(12, p.World.Length)]}")); Field("Saved hero", saved);
            Button("Resume at saved address", () => { var p = profiles[saved.Selected]; Connect(p.Host, p.Port, Creation(), p); });
            Button("Start local world + Resume selected hero", () => { var p = profiles[saved.Selected]; Launch(true, worldName.Text, listen.Text, p.Port, long.Parse(seed.Text), Creation(), p); });
        }
        Text("Local worlds: " + Path.Combine(appRoot, "worlds") + "\nPrivate reconnect profiles: " + Profiles.DirectoryPath);
        Button("Quit", () => Leave(true));
    }
    public void Toggle(string name)
    {
        if (!initialized) return;
        if (Panel.Length > 0) { ClosePanel(); return; }
        ClearInput(name != "map"); Panel = name; Input.MouseMode = Input.MouseModeEnum.Visible; panelVersion = ""; ShowPanel();
    }
    public void ClosePanel()
    {
        if (panel is not null) { ui.RemoveChild(panel); panel.QueueFree(); panel = null; }
        list = null;
        Panel = ""; ClearInput(); Input.MouseMode = DisplayServer.WindowIsFocused() ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
    }
    private void ShowPanel()
    {
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Frame(Panel == "shop" ? service : Panel.ToUpperInvariant());
        if (Panel is "connecting" or "starting") { Text("Waiting for dedicated authority and durable enrollment…"); Button("Cancel / stop owned host", () => Leave()); return; }
        if (Panel == "leaving") { Text("Saving and leaving. Waiting for durable acknowledgement and owned server shutdown…"); return; }
        if (Panel == "error")
        {
            Text("Progress remains at the dedicated server's last checkpoint. Profiles are never erased on error.");
            if (pendingProfile is not null && !profileStored) Button("Retry private profile write", () => { Profiles.Save(pendingProfile); profileStored = true; Message = "Profile secured. Leave, then Resume."; panelStatus.Text = Message; });
            Button("Return / stop owned host", () => Leave()); Button("Quit safely", () => Leave(true)); return;
        }
        if (Snapshot is null) return;
        switch (Panel)
        {
            case "inventory": Inventory(); break;
            case "skills": SkillPanel(); break;
            case "shop": ShopPanel(); break;
            case "goals": GoalsPanel(); break;
            case "map":
                Text("World boundary and your position only. Time and committed movement continue.");
                body.AddChild(new BoundaryOverview { Remote = this, CustomMinimumSize = new(650, 310) }); break;
            case "help":
                Text("WASD move · Shift sprint · Space jump/swim · E service → loot → climb/detach\nMouse look · Wheel zoom · M1 basic attack · M2 special/block · M3 moving dodge\n1–4/R purchased skills · Q selected quick item · B inventory · X skills · M map\nEscape live menu · F3 profiling · F1 this help\n\nSelect items/skills, then explicitly Equip / Use / Spend. Panels do NOT pause combat.\nEnemies show warnings above their heads. Clear guards, then free nearby captives in Goals.\nShared loot has one owner after pickup. Death keeps possessions and XP.\nInn recovery sets respawn. Sleep requires every connected hero's explicit consent.\nSave waits for server acknowledgement; revision/pending status is always visible.\nLeave saves before disconnect. Reconnect uses your privately stored world-bound capability."); break;
            default:
                Text("Dedicated authority remains live. Save status reflects the server, not a local preview.\nLeaving an owned Solo/Host also stops that server and disconnects its guests.\nWorld checkpoint: " + (WorldRoot.Length > 0 ? Path.Combine(WorldRoot, "checkpoint.json") : "remote host storage"));
                Button("Save now", () => Act("save")); Button("Help", () => { Panel = "help"; ShowPanel(); });
                Button("Save + Leave (stop owned host)", () => Leave()); Button("Save + Quit", () => Leave(true)); break;
        }
        Button("Close", ClosePanel);
        var choices = panel!.FindChildren("*", "OptionButton", true, false).OfType<OptionButton>().ToArray();
        for (var i = 0; i < Math.Min(choices.Length, selectedOptions.Length); i++)
            for (var n = 0; n < choices[i].ItemCount; n++) if (choices[i].GetItemText(n) == selectedOptions[i]) { choices[i].Select(n); break; }
        if (list is not null && selectedRow is not null)
            for (var i = 0; i < list.ItemCount; i++) if (list.GetItemText(i) == selectedRow) { list.Select(i); break; }
        panelVersion = PanelStateVersion();
    }
    private ItemList List()
    {
        list = new ItemList { CustomMinimumSize = new(680, 200) }; body.AddChild(list); return list;
    }
    private int Selected() => list is { } entries && entries.GetSelectedItems().Length > 0 ? entries.GetSelectedItems()[0] : -1;
    private static string ItemText(SavedItem item) => $"{item.Count}× {item.Subtype} · power {item.Level} · rarity {item.Rarity} · {item.Material}";
    private void Inventory()
    {
        var state = Snapshot!.OwnHero.State;
        Text($"Coins {state.Coins} · Level {state.Level} · Power {Rules.Power((int)state.Level)}\nEquipped: {string.Join(", ", state.Equipment.Select(e => e.Key + "=" + e.Value.Item.Subtype))}");
        foreach (var item in state.Bag) ListOnce().AddItem(ItemText(item));
        var slots = Game.Catalog.Get<EquipmentSlotsSource>("equipment-slots").Slots.Where(s => s.Accepts.Count > 0).Select(s => s.Id).ToArray();
        var slot = Options(slots); slot.Select(Array.IndexOf(slots, "main-hand")); Field("Equipment slot", slot);
        Button("Equip selected item", () => { if (Selected() >= 0) Send(new ClientMessage { Type = "action", Action = "equip", Index = Selected(), Slot = slots[slot.Selected] }); });
        Button("Use selected item", () => { if (Selected() >= 0) Send(new ClientMessage { Type = "action", Action = "consume", Index = Selected() }); });
        Button("Quick select (Q)", () => { if (Selected() >= 0) { quickBag = Selected(); Message = "Quick item selected"; } });
        Button("Unequip slot", () => Send(new ClientMessage { Type = "action", Action = "unequip", Slot = slots[slot.Selected] }));
    }
    private ItemList ListOnce() => list ??= List();
    private void SkillPanel()
    {
        Text($"Banked points: {Snapshot!.OwnHero.State.Banked} · spending is distinct from activation.");
        var skills = Skills(); var entries = List();
        foreach (var (id, row) in skills) entries.AddItem($"{row.Name} · {Snapshot.OwnHero.State.Points.GetValueOrDefault(id)?.Points ?? 0} points");
        Button("Spend one point", () => { if (Selected() >= 0) Act("spend_skill", skills[Selected()].Id); });
    }
    private void GoalsPanel()
    {
        foreach (var site in Snapshot!.Sites)
        {
            var delta = new Position(site.Geometry.Entry[0], site.Geometry.Floor, site.Geometry.Entry[1]) - Pixlnd.Domain.Simulation.Position.From(Own!.Position);
            Text($"{site.Geometry.Family} · {(site.Completed ? "complete" : site.Cleared ? "guards defeated" : "guards remain")}\n{delta.HorizontalLength:0} blocks · east {delta.X:0}, south {delta.Z:0}");
            if (site.Geometry.Family == SavedSiteFamily.Supplier && !site.Completed) Button("Free captive (nearby after guards)", () => Act("free_captive", site.Id));
        }
    }
    private void ShopPanel()
    {
        if (service == "inn")
        {
            Text("Recover fully and set respawn here. Sleep needs unanimous explicit consent.");
            Button("Recover / set respawn", () => Act("recover")); Button("Propose sleep", () => Act("inn_propose"));
            Button("Accept sleep", () => { if (Snapshot!.InnProposal is { } p) Act("inn_accept", p.Id); });
            Button("Refuse sleep", () => { if (Snapshot!.InnProposal is { } p) Act("inn_refuse", p.Id); });
            Button("Cancel own proposal", () => { if (Snapshot!.InnProposal is { } p) Act("inn_cancel", p.Id); });
        }
        else if (service == "class-trainer") { Text($"Respec: {Game.Settlement.Trainer.RespecFeePerLevel * Snapshot!.OwnHero.State.Level} coins"); Button("Respec", () => Act("respec")); }
        else
        {
            var entries = List(); foreach (var offer in shopOffers) entries.AddItem(ItemText(offer.Item) + $" · {offer.Price} coins");
            Button("Refresh shared stock", () => Send(new ClientMessage { Type = "action", Action = "shop", Service = service }));
            Button("Buy selected offer", () => { if (Selected() >= 0) Send(new ClientMessage { Type = "action", Action = "buy", Service = service, Target = shopOffers[Selected()].Id }); });
            var bag = Options(Snapshot!.OwnHero.State.Bag.Select(ItemText)); Field("Sell bag entry", bag);
            Button("Sell selected bag entry", () => { if (bag.Selected >= 0) Send(new ClientMessage { Type = "action", Action = "sell", Service = service, Index = bag.Selected }); });
        }
    }
    private string PanelStateVersion() => Convert.ToBase64String(SessionProtocol.Bytes(Snapshot!.OwnHero.State)) + string.Join(";", Snapshot.Sites.Select(s => $"{s.Id}:{s.Cleared}:{s.Completed}"));
    private void RefreshLivePanel()
    {
        if (panel is null) return;
        panelStatus.Text = Message + (Snapshot?.InnProposal is { } p ? "\nSleep proposal " + p.Id + " · accept/refuse at inn" : "");
        if (Panel is not ("inventory" or "skills" or "goals" or "shop")) return;
        var version = PanelStateVersion();
        if (version == panelVersion) return;
        panelVersion = version; list = null; ShowPanel();
    }
    private void UpdateHud()
    {
        var s = Snapshot!; var own = Own!; var p = s.OwnHero;
        status.Text = $"{p.Name} · {p.Race} {p.State.ClassId}/{p.State.Spec} · Level {p.State.Level} · XP {p.State.Xp}/{Rules.XpToNext((int)p.State.Level)} · {p.State.Coins} coins\nHP {Bar(own.Hp, own.MaxHp)} {own.Hp:0}/{own.MaxHp:0} · MP {own.Mp:0} · Stamina {own.Stamina:0}\nSAVE: {Client.SaveStatus} · committed revision {Client.SaveRevision} · Day {s.Day} {s.Clock / Game.Design.Time.DayS * 24:00.0}h\n{(s.Blocking ? "Blocking " : "")} {(s.Climbing ? "Climbing" : "")}";
        party.Text = "PARTY · " + Host + ":" + Port + "\n" + string.Join("\n", s.Actors.Where(a => a.Appearance is not null).Select(a => $"{a.Label} L{a.Level} · HP {a.Hp:0}/{a.MaxHp:0}")) + $"\n{s.Sites.Count(t => t.Completed)}/{s.Sites.Length} local sites complete";
        prompt.Text = (own.Dead ? "Defeated — waiting for authoritative respawn; possessions retained" : Message) + "\nM1 Basic · M2 Special/Block · E Interact · B Bag · X Skills · F1 Help · Escape Save/Leave\n" + string.Join("  ", Enumerable.Range(1, 4).Select(i => $"{i}: {SkillId(i) ?? "—"}")) + " · " + string.Join(" ", s.Cooldowns.Where(c => c.Value > 0).Select(c => $"{c.Key} {c.Value:0.0}s"));
        if (debugLevel > 0) party.Text += $"\nFPS {Engine.GetFramesPerSecond()} · zones {Terrain!.ZoneCount}" + (debugLevel > 1 ? "\n" + OS.GetName() + " · " + RenderingServer.GetVideoAdapterName() + "\n" + Pixlnd.Domain.Simulation.Position.From(own.Position) : "");
    }
    private static string Bar(double value, double max) => new string('▰', Math.Clamp((int)(value / max * 10), 0, 10)).PadRight(10, '▱');
}
