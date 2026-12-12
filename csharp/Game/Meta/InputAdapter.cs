using Godot;
using Pixlnd.Domain.Generated;
using Pixlnd.Domain.Simulation;

namespace Pixlnd.Game.Meta;

public sealed class InputAdapter
{
    private readonly Main game;
    private readonly Dictionary<string, string> bindings;
    private readonly HashSet<Key> held = [];
    private readonly IReadOnlyList<(string Id, AbilitySourceRow Row)> treeSkills;
    private bool jump;
    private bool chargedSpecial;
    public bool SpecialHeld { get; private set; }
    public int QuickBagIndex { get; set; }

    public InputAdapter(Main owner)
    {
        game = owner;
        bindings = game.Catalog.Get<KeybindsSource>("keybinds").Entries.Single(e => e.Key == "hybrid").Value.Entries.ToDictionary(e => e.Key, e => e.Value);
        var portable = game.Hero!.Portable;
        treeSkills = game.Catalog.Get<AbilitiesSource>("abilities").Entries
            .Where(e => e.Value.AlphaTree.IsPresent && Belongs(e.Value, portable.State.ClassId, portable.State.Spec))
            .Select(e => (e.Key, e.Value)).ToArray();
        if (bindings["move"] != "WASD") throw new InvalidOperationException("Unsupported admitted move binding");
    }

    public void Inject(InputEvent input) => game.GetViewport().PushInput(input, true);

    public void Clear(bool stopMovement = true)
    {
        held.Clear(); jump = false; SpecialHeld = false; chargedSpecial = false;
        if (game.World is not { } world || game.Hero is not { } hero) return;
        if (stopMovement) world.Move(hero.Id, default);
        world.Block(hero.Id, false); world.Charge(hero.Id, false);
    }

    public Position Direction
    {
        get
        {
            var x = (held.Contains(Key.D) ? 1 : 0) - (held.Contains(Key.A) ? 1 : 0);
            var z = (held.Contains(Key.W) ? 1 : 0) - (held.Contains(Key.S) ? 1 : 0);
            var direction = game.Camera!.Right * x + game.Camera.Forward * z;
            return direction.Length > 1 ? direction.Normalized : direction;
        }
    }

    public void Tick()
    {
        if (game.World is not { } world || game.Hero is not { } hero || game.Hud!.Modal) return;
        var direction = Direction;
        var vertical = hero.Climbing ? (held.Contains(Key.W) ? 1 : 0) - (held.Contains(Key.S) ? 1 : 0) : held.Contains(Key.Space) ? 1 : 0;
        world.Move(hero.Id, new(direction.X, direction.Z, held.Contains(Key.Shift), jump, held.Contains(Key.Space), vertical));
        world.Aim(hero.Id, game.Camera!.Aim); jump = false;
    }

    public bool Handle(InputEvent input)
    {
        if (game.World is not { } world || game.Hero is not { } hero) return false;
        if (input is InputEventKey key)
        {
            if (key.Echo) return false;
            var code = key.PhysicalKeycode == Key.None ? key.Keycode : key.PhysicalKeycode;
            if (!key.Pressed) held.Remove(code);
            if (!key.Pressed) return false;
            if (Matches("menu", code)) { game.Hud!.Toggle("menu"); return true; }
            if (Matches("world-map", code)) { game.Hud!.Toggle("map"); return true; }
            if (Matches("inventory", code)) { game.Hud!.Toggle("inventory"); return true; }
            if (Matches("skills-window", code)) { game.Hud!.Toggle("skills"); return true; }
            if (Matches("help", code)) { game.Hud!.Toggle("help"); return true; }
            if (Matches("debug-menu", code)) { game.Hud!.CycleDebug(); return true; }
            if (Matches("interact", code) && game.Hud!.Panel == "shop") { game.Hud.Toggle("shop"); return true; }
            if (game.Hud!.Modal) return false;
            held.Add(code);
            if (Matches("jump", code)) jump = true;
            else if (Matches("interact", code)) Interact();
            else if (Matches("quick-item", code)) game.Hud.Result(world.UseConsumable(hero.Id, QuickBagIndex), "Use quick item");
            else if (Matches("ultimate", code)) Skill(4);
            else for (var slot = 1; slot <= 4; slot++) if (Matches($"class-skill-{slot}", code)) Skill(slot);
            return true;
        }
        if (input is InputEventMouseMotion motion && !game.Hud!.Modal)
        {
            game.Camera!.Look(motion.Relative); return true;
        }
        if (input is not InputEventMouseButton mouse) return false;
        if (!mouse.Pressed && mouse.ButtonIndex == MouseButton.Right && SpecialHeld)
        {
            SpecialHeld = false; world.Block(hero.Id, false);
            if (!game.Hud!.Modal && chargedSpecial) { if (world.Attack(hero.Id, true)) game.Swing(hero.Id); }
            else world.Charge(hero.Id, false);
            chargedSpecial = false;
            return true;
        }
        if (!mouse.Pressed || game.Hud!.Modal) return false;
        if (mouse.ButtonIndex == MouseButton.Left) { if (world.Attack(hero.Id)) game.Swing(hero.Id); }
        else if (mouse.ButtonIndex == MouseButton.Right)
        {
            SpecialHeld = true; world.Block(hero.Id, true);
            var cls = game.Catalog.Get<ClassesSource>("classes").Entries.Single(c => c.Key == hero.Portable.State.ClassId).Value;
            if (cls.SpecialAttackMode == AttackMode.Instant) { if (world.Attack(hero.Id, true)) game.Swing(hero.Id); }
            else chargedSpecial = world.Charge(hero.Id, true);
        }
        else if (mouse.ButtonIndex == MouseButton.Middle) { var d = Direction; world.Dodge(hero.Id, d.X, d.Z); }
        else if (mouse.ButtonIndex == MouseButton.WheelUp) game.Camera!.Zoom(-1);
        else if (mouse.ButtonIndex == MouseButton.WheelDown) game.Camera!.Zoom(1);
        return true;
    }

    private bool Matches(string action, Key key) => bindings.TryGetValue(action, out var value) && string.Equals(OS.GetKeycodeString(key), value, StringComparison.OrdinalIgnoreCase);

    public IReadOnlyList<(string Id, AbilitySourceRow Row)> Skills() => treeSkills;
    private static bool Belongs(AbilitySourceRow row, string cls, string spec)
    {
        if (row.AlphaTree.Value is { } tree && tree.TryGetProperty("class", out var owner)) return owner.GetString() == cls;
        return row.Owner.ValueKind == System.Text.Json.JsonValueKind.String ? row.Owner.GetString() is "all" || row.Owner.GetString() == cls || row.Owner.GetString() == spec : row.Owner.EnumerateArray().Any(v => v.GetString() == cls || v.GetString() == spec);
    }
    public string? SkillId(int slot) => Skills().Where(e => e.Row.AlphaTree.Value is { } t && (slot == 4 ? t.GetProperty("column").GetString() == "ultimate" : t.GetProperty("column").GetString() == "class" && (t.TryGetProperty("rank", out var rank) ? rank.GetInt32() : t.GetProperty("skill-slot").GetInt32()) == slot)).Select(e => e.Id).FirstOrDefault();
    private void Skill(int slot)
    {
        var id = SkillId(slot);
        if (id is not null) game.Hud!.Result(game.World!.UseAbility(game.Hero!.Id, id), id);
    }

    public void Interact()
    {
        var world = game.World!; var hero = game.Hero!;
        var land = world.Generator.LandAt(hero.Position);
        var npc = world.Services(land.X, land.Z).Where(n => (n.Position - hero.Position).Length <= game.Settlement.Npc.InteractRadius)
            .OrderBy(n => (n.Position - hero.Position).Length).ThenBy(n => n.Id, StringComparer.Ordinal).FirstOrDefault();
        if (npc is not null) { game.Hud!.OpenService(npc.Service); return; }
        var drop = world.Drops.Values.Where(d => (d.Position - hero.Position).Length <= game.Design.Loot.Ground.PickupRadius)
            .OrderBy(d => (d.Position - hero.Position).Length).ThenBy(d => d.Id, StringComparer.Ordinal).FirstOrDefault();
        if (drop is not null) { game.Hud!.Result(world.Pickup(hero.Id, drop.Id), "Pick up"); return; }
        game.Hud!.Result(world.Climb(hero.Id, !hero.Climbing), hero.Climbing ? "Detach" : "Climb");
    }
}
