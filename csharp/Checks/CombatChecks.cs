using Pixlnd.Domain;
using Pixlnd.Domain.Generated;
using Pixlnd.Domain.Simulation;

internal static class CombatChecks
{
    internal static void Run(Catalog catalog)
    {
        Check.Require(Rules.Mitigate(100, 999, 30, true, 0.1) == 70, "Resistance precedes block");
        Check.Require(Rules.Mitigate(50, 0, 30, true, 0.1) == 20 && Rules.Mitigate(100, 0, 200, true, 0.1) == 10, "Resistance is subtractive with a floor, not percentage");
        Check.Require(Rules.Mitigate(100, 999, 30, false, 0.1) == 10, "Physical armor floor");
        var world = new Expedition(catalog, 26879);
        var a = world.CreateHero("combat-a", "human", "warrior", "Alice");
        var b = world.CreateHero("combat-b", "elf", "mage", "Bob");
        var enemy = world.Enemies.Values.First(e => !e.Assignment.Boss);
        a.Position = enemy.Position - new Position(0, 0, 2.5);
        b.Position = a.Position + new Position(1, 0, 0);
        world.Face(a.Id, 0, 1);
        var hp = enemy.Hp;
        Check.Require(world.Attack(a.Id) && enemy.Hp < hp, "Actual melee damage");
        Check.Require(enemy.Threat[a.Id] > 0 && !enemy.Threat.ContainsKey(b.Id), "Threat is per enemy/player pair");
        var attempted = a.Mp;
        Check.Require(!world.Attack(a.Id, true) && a.Mp == attempted, "Rejected special spends nothing");
        var firstThreat = enemy.Threat[a.Id];
        world.Advance(0.25);
        Check.Require(Math.Abs(enemy.Threat[a.Id] - Math.Max(0, firstThreat - 0.25)) < 1e-8, "Continuous fractional threat decay");
        enemy.Dots.Add(new Dot(a.Id, "burning", 10, world.Elapsed + 0.5, world.Elapsed + 1, 0.5));
        enemy.Dots.Add(new Dot(a.Id, "burning", 20, world.Elapsed + 0.5, world.Elapsed + 1, 0.5));
        hp = enemy.Hp; world.Advance(0.5);
        Check.Require(Math.Abs(hp - enemy.Hp - 30) < 1e-8, "Independent simultaneous DOT applications");
        world.Advance(0.5);
        Check.Require(Math.Abs(hp - enemy.Hp - 60) < 1e-8 && enemy.Dots.Count == 0, "Inclusive final DOT ticks");
        var before = a.Hp;
        var melee = world.Enemies.Values.First(e => e.Assignment.Role == SavedRole.Melee && !e.Assignment.Boss);
        a.Position = melee.Position; b.Position = new(0, 255, 0);
        for (var i = 0; i < 30; i++) world.Advance(0.1);
        Check.Require(a.Hp < before, "Enemy autonomous windup/strike deals damage");
        a.Hp = a.MaxHp; a.StunUntil = 0; a.Data.State.Points["smash"] = new() { Ability = "smash", Points = 1 }; a.Stamina = 100;
        Check.Require(world.UseAbility(a.Id, "smash") && a.Stamina == 0 && a.Cooldown("smash", world.Elapsed) > 0, "Class dash cost/cooldown");
        Check.Require(!world.UseAbility(a.Id, "smash"), "No cooldown bypass");
        Check.Require(!world.Move(a.Id, new(double.NaN, 0)) && !world.Move(a.Id, new(2, 0)), "Nonfinite/overspeed intention rejects");
        Check.Require(world.Face(a.Id, 1, 0), "Authoritative facing");
        var clock = world.Clock; world.Advance(0.1); Check.Require(world.Clock > clock, "Shared clock advances");
        var thrown = false; try { world.Advance(2); } catch (ArgumentOutOfRangeException) { thrown = true; }
        Check.Require(thrown, "Host step must be bounded");
        CheckProjectilesAndCyclone(catalog);
        CheckAllRuntimes(catalog);
        Console.WriteLine("Combat: real melee/AI damage, Resistance/armor, independent DOT, pair threat decay, ability costs/cooldowns and invalid intentions passed.");
    }

    private static void CheckProjectilesAndCyclone(Catalog catalog)
    {
        var world = new Expedition(catalog, 26879); var ranger = world.CreateHero("ranged", "human", "ranger", "Ranger");
        var target = world.Enemies.Values.First(e => !e.Data.Boss);
        foreach (var e in world.Enemies.Values) e.StunUntil = 100000;
        ranger.Position = target.Position - new Position(0, 0, 10); world.Face(ranger.Id, 0, 1);
        var hp = target.Hp; Check.Require(world.Attack(ranger.Id), "Real arrow spawned");
        for (var i = 0; i < 12; i++) world.Advance(0.05);
        Check.Require(target.Hp < hp, "Swept arrow hits capsule above ground");
        var shooter = world.Enemies.Values.First(e => e.Data.Role == SavedRole.Mage && !e.Data.Boss); shooter.StunUntil = 0;
        ranger.Position = shooter.Position - new Position(0, 0, 10); var before = ranger.Hp;
        for (var i = 0; i < 45; i++) world.Advance(0.1);
        Check.Require(ranger.Hp < before, "Mage AI projectile produces actual player damage");
        var warrior = world.CreateHero("cyclone", "human", "warrior", "Cyclone");
        warrior.Position = target.Position;
        var front = target; var rear = world.Enemies.Values.First(e => e.Id != target.Id && !e.Data.Boss);
        front.Position = warrior.Position + new Position(0, 0, 2); rear.Position = warrior.Position - new Position(0, 0, 2);
        foreach (var e in world.Enemies.Values) e.StunUntil = 100000;
        warrior.Data.State.Points["cyclone"] = new() { Ability = "cyclone", Points = 1 }; warrior.Stamina = 100;
        world.Face(warrior.Id, 0, 1); var frontHp = front.Hp; var rearHp = rear.Hp;
        Check.Require(world.UseAbility(warrior.Id, "cyclone"), "Directional channel activation"); world.Advance(0.1);
        Check.Require(front.Hp < frontHp && rear.Hp == rearHp, "Cyclone initial contact is front-only");
        Check.Require(world.Unequip(warrior.Id, "main-hand"), "Remove committed weapon");
        for (var i = 0; i < 6; i++) world.Advance(0.1);
        Check.Require(rear.Hp < rearHp, "Cyclone committed strike survives unequip and sweeps current azimuth");
    }

    private static void CheckAllRuntimes(Catalog catalog)
    {
        var rules = new ItemRules(catalog); var count = 0;
        foreach (var spec in catalog.Get<SpecializationsSource>("specializations").Entries)
        {
            var world = new Expedition(catalog, 26879); var h = world.CreateHero("ability-hero", "human", spec.Value.Class, "Hero");
            h.Data.State.Spec = spec.Key;
            foreach (var (id, runtime) in rules.Runtimes.Where(e => rules.Belongs(h, e.Key)))
            {
                h.Active.Clear(); h.Cooldowns.Clear(); h.Hp = h.MaxHp; h.Stamina = 100; h.Mp = 100;
                h.Data.State.Points[id] = new() { Ability = id, Points = 1 };
                Check.Require(world.UseAbility(h.Id, id), $"Configured runtime {spec.Key}/{id}/{runtime.Runtime}");
                world.Advance(0.1); count++;
            }
        }
        Check.Require(count >= 24, "All configured class/spec runtimes exercised");
        Console.WriteLine($"Activated {count} admitted class/spec runtime entries.");
    }
}
