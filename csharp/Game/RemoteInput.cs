using Godot;
using Pixlnd.Domain.Generated;
using Pixlnd.Domain.Simulation;
using Pixlnd.Game.Meta;

namespace Pixlnd.Game;

public partial class RemotePlay
{
    private Dictionary<string, string> bindings = [];
    private readonly HashSet<Key> held = [];
    private bool jump, specialHeld, charged;
    private int quickBag;
    private ClientMessage? committedMove;
    public Position Direction
    {
        get
        {
            if (Camera is null) return default;
            var direction = Camera.Right * ((held.Contains(Key.D) ? 1 : 0) - (held.Contains(Key.A) ? 1 : 0))
                + Camera.Forward * ((held.Contains(Key.W) ? 1 : 0) - (held.Contains(Key.S) ? 1 : 0));
            return direction.Length > 1 ? direction.Normalized : direction;
        }
    }
    private bool Matches(string action, Key key) => bindings.TryGetValue(action, out var value) && string.Equals(OS.GetKeycodeString(key), value, StringComparison.OrdinalIgnoreCase);
    public void ClearInput(bool stop = true)
    {
        held.Clear(); jump = false; specialHeld = false; charged = false;
        if (Client.Connected && !leaving)
        {
            if (stop) { committedMove = new ClientMessage { Type = "action", Action = "move", X = 0, Z = 0 }; Send(committedMove); }
            Send(new ClientMessage { Type = "action", Action = "block", Pressed = false });
            Send(new ClientMessage { Type = "action", Action = "charge", Pressed = false });
        }
    }
    private void TickInput()
    {
        if (Panel.Length > 0)
        {
            if (Panel == "map" && committedMove is not null) Send(committedMove with { Jump = false });
            return;
        }
        var direction = Direction;
        committedMove = new ClientMessage { Type = "action", Action = "move", X = direction.X, Z = direction.Z, Sprint = held.Contains(Key.Shift), Jump = jump, JumpHeld = held.Contains(Key.Space), Vertical = Snapshot!.Climbing ? (held.Contains(Key.W) ? 1 : 0) - (held.Contains(Key.S) ? 1 : 0) : held.Contains(Key.Space) ? 1 : 0 };
        Send(committedMove); jump = false;
        var aim = Camera!.Aim; Send(new ClientMessage { Type = "action", Action = "aim", X = aim.X, Y = aim.Y, Z = aim.Z });
        if (specialHeld)
        {
            Send(new ClientMessage { Type = "action", Action = "block", Pressed = true });
            if (charged) Send(new ClientMessage { Type = "action", Action = "charge", Pressed = true });
        }
    }
    public override void _Input(InputEvent input)
    {
        if (input is InputEventKey { Pressed: true } key && (key.PhysicalKeycode == Key.Escape || key.Keycode == Key.Escape)) GD.Print($"CLIENT UI {DateTimeOffset.UtcNow:O} Escape {Lifecycle}");
        if (!focused || !initialized || leaving || failed) return;
        if (HandleInput(input)) GetViewport().SetInputAsHandled();
    }
    private bool HandleInput(InputEvent input)
    {
        if (input is InputEventKey key)
        {
            if (key.Echo) return false;
            var code = key.PhysicalKeycode == Key.None ? key.Keycode : key.PhysicalKeycode;
            if (!key.Pressed) { held.Remove(code); return false; }
            foreach (var (action, panelName) in new[] { ("menu", "menu"), ("inventory", "inventory"), ("skills-window", "skills"), ("world-map", "map"), ("help", "help") })
                if (Matches(action, code)) { Toggle(panelName); return true; }
            if (Matches("debug-menu", code)) { debugLevel = (debugLevel + 1) % 3; return true; }
            if (Matches("interact", code) && Panel == "shop") { ClosePanel(); return true; }
            if (Panel.Length > 0) return false;
            held.Add(code);
            if (Matches("jump", code)) jump = true;
            else if (Matches("interact", code)) Interact();
            else if (Matches("quick-item", code)) Send(new ClientMessage { Type = "action", Action = "consume", Index = quickBag });
            else if (Matches("ultimate", code)) Activate(4);
            else for (var slot = 1; slot <= 4; slot++) if (Matches($"class-skill-{slot}", code)) Activate(slot);
            return true;
        }
        if (input is InputEventMouseMotion motion && Panel.Length == 0) { Camera!.Look(motion.Relative); return true; }
        if (input is not InputEventMouseButton mouse) return false;
        if (!mouse.Pressed && mouse.ButtonIndex == MouseButton.Right && specialHeld)
        {
            specialHeld = false; Send(new ClientMessage { Type = "action", Action = "block", Pressed = false });
            if (Panel.Length == 0 && charged) Act("special_attack");
            else Send(new ClientMessage { Type = "action", Action = "charge", Pressed = false });
            charged = false; return true;
        }
        if (!mouse.Pressed || Panel.Length > 0) return false;
        if (mouse.ButtonIndex == MouseButton.Left) { Act("attack"); if (Own is { } own && avatars.TryGetValue(own.Id, out var view)) view.Swing(Snapshot!.Elapsed); }
        else if (mouse.ButtonIndex == MouseButton.Right)
        {
            specialHeld = true; Send(new ClientMessage { Type = "action", Action = "block", Pressed = true });
            var cls = Game.Catalog.Get<ClassesSource>("classes").Entries.Single(c => c.Key == Snapshot!.OwnHero.State.ClassId).Value;
            charged = cls.SpecialAttackMode != AttackMode.Instant;
            if (charged) Send(new ClientMessage { Type = "action", Action = "charge", Pressed = true }); else Act("special_attack");
        }
        else if (mouse.ButtonIndex == MouseButton.Middle) { var d = Direction; Send(new ClientMessage { Type = "action", Action = "dodge", X = d.X, Z = d.Z }); }
        else if (mouse.ButtonIndex == MouseButton.WheelUp) Camera!.Zoom(-1);
        else if (mouse.ButtonIndex == MouseButton.WheelDown) Camera!.Zoom(1);
        return true;
    }
    public void Interact()
    {
        var at = Pixlnd.Domain.Simulation.Position.From(Own!.Position);
        var npc = Snapshot!.Services.Where(n => (Pixlnd.Domain.Simulation.Position.From(n.Position) - at).Length <= Game.Settlement.Npc.InteractRadius)
            .OrderBy(n => (Pixlnd.Domain.Simulation.Position.From(n.Position) - at).Length).ThenBy(n => n.Id, StringComparer.Ordinal).FirstOrDefault();
        if (npc is not null) { service = npc.Service; shopOffers = []; Toggle("shop"); if (service.EndsWith("-shop", StringComparison.Ordinal)) Send(new ClientMessage { Type = "action", Action = "shop", Service = service }); return; }
        var drop = Snapshot.Drops.Where(d => (Pixlnd.Domain.Simulation.Position.From(d.Position) - at).Length <= Game.Design.Loot.Ground.PickupRadius)
            .OrderBy(d => (Pixlnd.Domain.Simulation.Position.From(d.Position) - at).Length).ThenBy(d => d.Id, StringComparer.Ordinal).FirstOrDefault();
        if (drop is not null) { Act("pick_up", drop.Id); return; }
        Send(new ClientMessage { Type = "action", Action = "climb", Pressed = !Snapshot.Climbing });
    }
    private (string Id, AbilitySourceRow Row)[] Skills() => Game.Catalog.Get<AbilitiesSource>("abilities").Entries
        .Where(e => e.Value.AlphaTree.Value is { } tree && (tree.TryGetProperty("class", out var owner) ? owner.GetString() == Snapshot!.OwnHero.State.ClassId : Belongs(e.Value)))
        .Select(e => (e.Key, e.Value)).ToArray();
    private bool Belongs(AbilitySourceRow row)
    {
        var state = Snapshot!.OwnHero.State;
        bool Match(string? s) => s == "all" || s == state.ClassId || s == state.Spec;
        return row.Owner.ValueKind == System.Text.Json.JsonValueKind.String ? Match(row.Owner.GetString()) : row.Owner.EnumerateArray().Any(v => Match(v.GetString()));
    }
    private string? SkillId(int slot) => Skills().Where(e => e.Row.AlphaTree.Value is { } t && (slot == 4 ? t.GetProperty("column").GetString() == "ultimate" : t.GetProperty("column").GetString() == "class" && (t.TryGetProperty("rank", out var rank) ? rank.GetInt32() : t.GetProperty("skill-slot").GetInt32()) == slot)).Select(e => e.Id).FirstOrDefault();
    private void Activate(int slot) { if (SkillId(slot) is { } id) Act("ability", id); }
}
