using System.Text.Json;
using Pixlnd.Domain.Generated;

namespace Pixlnd.Domain.Simulation;

public sealed partial class Expedition
{
    private readonly HashSet<(int X, int Z)> generatedZones = [];
    /// <summary>Optional server-owned local navigation suggestion, still swept/visibility checked by authority.</summary>
    public Func<Position, Position, double, Position>? Navigate { get; set; }

    public void EnsureZone(int x, int z)
    {
        if (generatedZones.Contains((x, z)) || !heroes.Values.Any(h => h.Connected)) return;
        var plan = AmbientPlan(x, z);
        foreach (var member in plan)
            if (!enemies.ContainsKey(member.Id)) enemies.Add(member.Id, SpawnAmbient(member, Day));
        generatedZones.Add((x, z));
    }
    private List<AmbientMember> AmbientPlan(int x, int z)
    {
        var size = (double)design.Terrain.ZoneBlocks;
        var coord = Generator.LandAt(new(x * size, 0, z * size));
        var land = EnsureLand(coord.X, coord.Z);
        var species = creatureRows;
        var rosters = landscapeRosters;
        if (!rosters.TryGetValue(land.Landscape, out var roster)) throw new DomainAdmissionException([$"gen-spawns: missing roster {land.Landscape}"]);
        var candidates = roster.Where(id => species.TryGetValue(id, out var row) && !design.Spawns.SkipCategories.Contains(Rules.Element(row.Cat).GetString()!)).ToArray();
        var rng = new Random((int)(Seeded.Hash(Generator.Seed, x, z, 700) & int.MaxValue));
        var groups = rng.Next((int)design.Spawns.GroupsPerZone[0], (int)design.Spawns.GroupsPerZone[1] + 1);
        var plan = new List<AmbientMember>();
        for (var group = 0; group < groups && candidates.Length > 0; group++)
        {
            var id = candidates[rng.Next(candidates.Length)]; var row = species[id];
            var p = new Position((x + rng.NextDouble()) * size, 0, (z + rng.NextDouble()) * size);
            var ground = Generator.NaturalHeight(p.X, p.Z);
            var aquatic = row.Cat == CreatureCategory.Aquatic;
            if (aquatic != (ground < Generator.SeaLevel)) continue;
            var village = new Position(land.Data.Village.Centre[0], 0, land.Data.Village.Centre[1]);
            if ((p - village).HorizontalLength <= settlement.NoHostilesWithin + design.Spawns.Ai.Leash + (double)design.Spawns.GroupSpread) continue;
            if (land.Data.Sites.Any(s => s.Components.Any(c => p.X >= c[0] - design.Spawns.Ai.Leash && p.X <= c[0] + c[2] + design.Spawns.Ai.Leash && p.Z >= c[1] - design.Spawns.Ai.Leash && p.Z <= c[1] + c[3] + design.Spawns.Ai.Leash))) continue;
            var groupRange = row.Group.Value is { ValueKind: JsonValueKind.Array } range ? range.EnumerateArray().Select(v => v.GetInt32()).ToArray() : design.Spawns.DefaultGroup.Select(v => (int)v).ToArray();
            var count = rng.Next(groupRange[0], groupRange[1] + 1);
            var rawHostility = row.H.Value!.Value.GetString()!;
            var hostility = rawHostility == "V" ? rng.NextDouble() < design.Spawns.VariableHostility.H ? SavedHostility.H : SavedHostility.N : rawHostility[0] switch { 'H' => SavedHostility.H, 'N' => SavedHostility.N, 'P' => SavedHostility.P, 'F' => SavedHostility.F, _ => throw new DomainAdmissionException([$"creatures[{id}].h: unsupported ambient classification"]) };
            var roleName = row.Role.Value is { ValueKind: JsonValueKind.String } roleValue ? roleValue.GetString()! : Rules.Element(design.CreatureRoles.Default).GetString()!;
            var roll = rng.NextDouble(); var weights = design.CreatureRoles.AnyClass;
            var role = roleName == "any-class" ? roll < weights.Entries.Single(e => e.Key == GeneratorRole.Melee).Value ? SavedRole.Melee : roll < weights.Entries.Single(e => e.Key == GeneratorRole.Melee).Value + weights.Entries.Single(e => e.Key == GeneratorRole.Ranged).Value ? SavedRole.Ranged : SavedRole.Mage : roleName == "ranged" ? SavedRole.Ranged : roleName == "mage" ? SavedRole.Mage : SavedRole.Melee;
            var power = design.EnemyHp.PowerBase[0] + rng.NextDouble() * (design.EnemyHp.PowerBase[1] - design.EnemyHp.PowerBase[0]);
            for (var member = 0; member < count; member++)
            {
                var home = p + new Position((rng.NextDouble() * 2 - 1) * (double)design.Spawns.GroupSpread, 0, (rng.NextDouble() * 2 - 1) * (double)design.Spawns.GroupSpread);
                home = home with { Y = aquatic ? Generator.SeaLevel - design.Movement.Hitbox.Normal[1] : HeightAt(home.X, home.Z) };
                if (!Generator.InBounds(home)) continue;
                var key = $"ambient/{x},{z}/{group}/{member}";
                var assignment = new SavedAssignment { Key = key, Pack = $"ambient/{x},{z}/{group}", Role = role, Home = home.ToList(), Tier = 0, Boss = false, Seed = Seeded.Hash(Generator.Seed, x, z, group * 100 + member) & long.MaxValue, Special = "", Spirit = "" };
                plan.Add(new(key, assignment, id, power, hostility, land));
            }
        }
        return plan;
    }
    private Enemy SpawnAmbient(AmbientMember member, long cycle, int? savedLevel = null)
    {
        var party = heroes.Values.Where(h => h.Connected).Select(h => (int)h.Data.State.Level).ToArray();
        var low = party.Length == 0 ? 1 : Math.Max(1, party.Min() - (int)design.EnemyLevel.Below);
        var high = party.Length == 0 ? 1 : Math.Max(1, party.Max() + (int)design.EnemyLevel.Above);
        var level = savedLevel ?? (int)Math.Round(low + (high - low) * member.Land.Danger, MidpointRounding.AwayFromZero);
        var hp = Rules.Curve(level) * 200 * Math.Pow(2, member.Power * 0.25);
        var damage = Rules.Curve(level) * design.Combat.EnemyAttack.Mult * Math.Pow(2, member.Power * 0.25);
        return new Enemy(member.Id, "", member.Assignment, level, hp, damage) { Land = member.Land, Species = member.Species, Hostility = member.Hostility, PowerBase = member.Power, Cycle = cycle };
    }
    private void RenewAmbient()
    {
        if (!heroes.Values.Any(h => h.Connected)) return;
        foreach (var e in enemies.Values.Where(e => e.SiteId == "" && !e.Alive && e.Cycle < Day).ToArray())
            enemies[e.Id] = SpawnAmbient(new(e.Id, e.Data, e.Species, e.PowerBase, e.Hostility, e.Land), Day);
    }
    private Position NavigateEnemy(Enemy e, Position target, double distance)
    {
        var suggested = Navigate?.Invoke(e.Position, target, distance) ?? e.Position + (target - e.Position).Horizontal.Normalized * Math.Min(distance, (target - e.Position).HorizontalLength);
        if (!suggested.Finite || (suggested - e.Position).Length > distance + 1e-8) return e.Position;
        if (!Visible(e.Position, suggested)) return e.Position;
        var next = ResolveMove(e.Position, suggested, e.Id);
        var height = HeightAt(next.X, next.Z);
        if (height > e.Position.Y + design.Movement.StepUp) return e.Position;
        if (creatureRows[e.Species].Cat != CreatureCategory.Aquatic) next = next with { Y = height };
        return next;
    }
    private void Wander(Enemy e, double dt)
    {
        var home = Position.From(e.Data.Home);
        if (!e.Wandering)
        {
            if (e.WanderAt > Elapsed) return;
            var angle = random.NextDouble() * Math.Tau; var radius = random.NextDouble() * (double)design.Spawns.Ai.WanderRadius;
            e.WanderTarget = home + new Position(Math.Sin(angle) * radius, 0, Math.Cos(angle) * radius); e.Wandering = true;
        }
        var before = e.Position;
        e.Position = NavigateEnemy(e, e.WanderTarget, design.Spawns.Ai.Walk * dt);
        if ((e.Position - e.WanderTarget).HorizontalLength <= design.Spawns.Ai.Walk * dt || e.Position == before)
        {
            e.Wandering = false;
            e.WanderAt = Elapsed + (double)design.Spawns.Ai.WanderPauseS[0] + random.NextDouble() * (double)(design.Spawns.Ai.WanderPauseS[1] - design.Spawns.Ai.WanderPauseS[0]);
        }
    }
    private void RestoreAmbient(Dictionary<string, SavedMobEntry> saved)
    {
        var zones = new Dictionary<(int X, int Z), List<string>>();
        foreach (var id in saved.Keys)
        {
            var parts = id.Split('/');
            if (parts.Length != 4 || parts[0] != "ambient") throw new DomainAdmissionException(["world.mobs: invalid ambient identity"]);
            var coords = parts[1].Split(',');
            if (coords.Length != 2 || !int.TryParse(coords[0], out var x) || !int.TryParse(coords[1], out var z)) throw new DomainAdmissionException(["world.mobs: invalid ambient zone"]);
            var land = Generator.LandAt(new(x * (double)design.Terrain.ZoneBlocks, 0, z * (double)design.Terrain.ZoneBlocks));
            if (!lands.ContainsKey(land)) throw new DomainAdmissionException(["world.mobs: missing ambient land"]);
            if (!zones.TryGetValue((x, z), out var ids)) zones.Add((x, z), ids = []);
            ids.Add(id);
        }
        foreach (var (zone, ids) in zones)
        {
            var plan = AmbientPlan(zone.X, zone.Z);
            if (!plan.Select(p => p.Id).ToHashSet().SetEquals(ids)) throw new DomainAdmissionException(["world.mobs: partial ambient zone population"]);
            foreach (var member in plan)
            {
                var value = saved[member.Id].Value;
                if (value.Level > int.MaxValue) throw new DomainAdmissionException(["world.mobs: level outside runtime range"]);
                var enemy = SpawnAmbient(member, (long)value.Cycle, (int)value.Level);
                if (value.Species != member.Species || value.Hostility != member.Hostility || value.Role != member.Assignment.Role || value.Seed != member.Assignment.Seed || value.PowerBase != member.Power || !value.Home.SequenceEqual(member.Assignment.Home) || value.MaxHp.GetDouble() != enemy.MaxHp || value.Damage != enemy.Damage || value.Hp > enemy.MaxHp || value.Dead != (value.Hp == 0) || !Generator.InBounds(Position.From(value.Position))) throw new DomainAdmissionException([$"world.mobs[{member.Id}]: current ambient incarnation mismatch"]);
                enemy.Hp = value.Hp; enemy.Position = Position.From(value.Position); enemy.Returning = value.Combat.Returning;
                enemy.Target = value.Combat.Current.Length == 0 ? null : value.Combat.Current; enemy.Taunter = value.Combat.Taunt.Length == 0 ? null : value.Combat.Taunt; enemy.TauntUntil = Elapsed + value.Combat.TauntLeft;
                enemy.NextOrder = (long)value.Combat.NextOrder;
                if (!value.Combat.Threat.Keys.ToHashSet().SetEquals(value.Combat.Order.Keys)) throw new DomainAdmissionException(["world.mobs: inconsistent threat/order pairs"]);
                foreach (var (hero, threat) in value.Combat.Threat) enemy.Threats.Add(hero, new Threat(threat.Amount.GetDouble(), (long)value.Combat.Order[hero].Order));
                enemy.Provoked.UnionWith(value.Combat.Provoked.Where(p => p.Value.Provoked).Select(p => p.Key));
                enemies.Add(enemy.Id, enemy);
            }
            generatedZones.Add(zone);
        }
    }

    private sealed record AmbientMember(string Id, SavedAssignment Assignment, string Species, double Power, SavedHostility Hostility, Land Land);
}
