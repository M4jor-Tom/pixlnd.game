using System.Text.Json;
using Pixlnd.Domain.Generated;

namespace Pixlnd.Domain.Simulation;

public sealed partial class Expedition
{
    private readonly Dictionary<string, double> charges = [];
    public bool Charge(string id, bool held)
    {
        if (!CanAct(id, out var h)) return false;
        if (!held) { charges.Remove(id); return true; }
        if (!h.Data.State.Equipment.ContainsKey("main-hand") || h.Mp < design.SpecialAttack.MinMp) return false;
        charges.TryAdd(id, Elapsed); return true;
    }
    public bool Attack(string id, bool special = false)
    {
        if (!CanAct(id, out var h) || Elapsed < h.AttackAt || !h.Data.State.Equipment.TryGetValue("main-hand", out var main) || h.Active.Any(a => a.Id == "cyclone" || a.Runtime?.Runtime == AbilityRuntimeKind.Heal)) return false;
        double charged = 0;
        if (special)
        {
            var instant = items.Classes[h.Data.State.ClassId].SpecialAttackMode == AttackMode.Instant;
            if (!instant && !charges.ContainsKey(id)) return false;
            charged = instant ? h.Mp : Math.Min(h.Mp, (Elapsed - charges[id]) * design.SpecialAttack.ChargeMpPerS);
            charges.Remove(id);
            if (charged < design.SpecialAttack.MinMp) return false;
        }
        h.Consumable = null;
        var move = MoveDefinition(main.Item.Subtype, special ? "m2" : "m1");
        var damage = items.Damage(h);
        if (special) { damage /= 1 + h.Combo * design.Combat.Combo.BonusPerHit; damage *= 1 + charged / (double)design.Resources.Mp.Max * (design.SpecialAttack.DamageMultAtFull - 1); h.Mp -= charged; }
        foreach (var active in h.Active.Where(a => a.Id != "dodge-roll")) damage *= active.Runtime.DamageMult.Value ?? 1;
        damage = Critical(h, damage) * Rules.Number(move, "damage-mult", 1);
        h.AttackAt = Elapsed + design.Combat.BasicAttack.SwingS * Rules.Number(move, "swing-mult", 1) / (1 + items.RolledStat(h, "haste"));
        var statuses = move.TryGetProperty("applies", out var applies) ? applies.EnumerateArray().Select(e => e.GetString()!).ToArray() : [];
        if (special && random.NextDouble() < charged / (double)design.Resources.Mp.Max * design.SpecialAttack.StunChanceAtFull) statuses = [.. statuses, "stun"];
        if (!special && move.TryGetProperty("finisher", out var finisher) && (h.Combo + 1) % finisher.GetProperty("every").GetInt32() == 0 && random.NextDouble() < finisher.GetProperty("chance").GetDouble()) statuses = [.. statuses, .. finisher.GetProperty("applies").EnumerateArray().Select(v => v.GetString()!)];
        if (move.TryGetProperty("lunge", out var lunge)) h.Position = ResolveMove(h.Position, h.Position + h.Facing * lunge.GetDouble(), h.Id);
        var kind = Rules.Text(move, "kind");
        if (kind == "projectile") Fire(h.Id, false, h.Position, h.AimDirection, move, damage, h.Data.State.ClassId == "mage", statuses, basic: !special);
        else
        {
            var centre = h.Position + h.Facing * (kind == "melee" ? Rules.Flag(move, "around") ? 0 : design.Combat.BasicAttack.Reach : Rules.Number(move, "range"));
            if (kind is "beam" or "at-cursor")
            {
                var range = Rules.Number(move, "range");
                var eye = h.Position + new Position(0, HeroHeight(h) / 2, 0);
                centre = eye + h.AimDirection * range;
                if (Raycast?.Invoke(eye, centre) is { } impact && impact.Finite && (impact - eye).Length <= range) centre = impact;
                var nearest = enemies.Values.Where(e => e.Alive && (e.Position - h.Position).Length <= range && DistanceToSegment(e.Position, h.Position, centre) <= Rules.Number(move, "radius") && Visible(h.Position, e.Position)).OrderBy(e => (e.Position - h.Position).Length).FirstOrDefault();
                if (nearest is not null) centre = nearest.Position;
            }
            var radius = kind == "melee" ? design.Combat.BasicAttack.HitRadius * Rules.Number(move, "radius-mult", 1) : Rules.Number(move, "radius");
            var hits = Strike(h, centre, radius, damage, statuses, basic: !special);
            if (hits == 0) h.Combo = 0;
        }
        return true;
    }
    private double Critical(Hero h, double damage)
    {
        var chance = items.RolledStat(h, "crit") + h.Stealth * design.Defence.Stealth.CritAddAtFull;
        foreach (var active in h.Active.Where(a => a.Id != "dodge-roll")) chance += active.Runtime.CritAdd.Value ?? 0;
        var crit = h.NextCrit || random.NextDouble() < Math.Min(1, chance); h.NextCrit = false;
        return crit ? damage * (design.Crit.Multiplier + Math.Max(0, chance - 1)) : damage;
    }

    private JsonElement MoveDefinition(string weapon, string key)
    {
        var moves = design.Movesets.Entries.ToDictionary(e => e.Key, e => e.Value);
        var visited = new HashSet<string>();
        while (moves.TryGetValue(weapon, out var entry))
        {
            if (!visited.Add(weapon)) throw new InvalidOperationException("Moveset alias cycle");
            if (entry.TryGetProperty("as", out var alias)) { weapon = alias.GetString()!; continue; }
            return entry.GetProperty(key);
        }
        return Rules.Element(design.Movesets.Default).GetProperty(key);
    }
    private int Strike(Hero hero, Position centre, double radius, double damage, string[] statuses, bool basic = false)
    {
        DamageContents(centre, radius, damage, hero.Id);
        var hits = 0;
        foreach (var enemy in enemies.Values.Where(e => e.Alive && (e.Position - centre).Length <= radius).ToArray())
            if (Visible(hero.Position, enemy.Position)) { HitEnemy(hero, enemy, damage, statuses, grantResources: hits == 0, gainMp: basic); hits++; }
        if (damage > 0 && hits == 0) hero.Combo = 0;
        return hits;
    }
    private void HitEnemy(Hero hero, Enemy enemy, double raw, string[] statuses, bool dot = false, bool grantResources = true, bool gainMp = false)
    {
        if (!enemy.Alive) return;
        var damage = raw;
        if (hero.Data.State.ClassId == "mage" && !dot) damage = Rules.Mitigate(damage, 0, (double)design.Combat.CreatureResistance, true, design.Combat.ArmorFloor);
        if (enemy.Returning) damage *= 1 - design.Spawns.Ai.ReturnDamageReduction;
        var actual = Math.Min(enemy.Hp, damage); enemy.Hp -= actual;
        if (actual > 0 && enemy.Hostility == SavedHostility.N)
            foreach (var member in enemies.Values.Where(m => m.SiteId == enemy.SiteId && m.Data.Pack == enemy.Data.Pack && m.Hostility == SavedHostility.N)) member.Provoked.Add(hero.Id);
        if (actual > 0 && hero.Stealth < 1)
        {
            if (!enemy.Threats.TryGetValue(hero.Id, out var threat)) enemy.Threats.Add(hero.Id, threat = new Threat(0, enemy.NextOrder++));
            threat.Value += design.Spawns.Ai.ThreatPerFullHp * actual / enemy.MaxHp;
        }
        if (!dot && actual > 0)
        {
            if (grantResources)
            {
                var cap = hero.Data.State.Equipment.TryGetValue("main-hand", out var main) ? items.Weapons[main.Item.Subtype].ComboCap.Value ?? design.Combat.Combo.DefaultCap : design.Combat.Combo.DefaultCap;
                hero.Combo = Math.Min(hero.Combo + 1, (int)cap); hero.ComboAt = Elapsed;
                if (gainMp && hero.Data.State.ClassId != "mage") hero.Mp = Math.Min((double)design.Resources.Mp.Max, hero.Mp + design.Resources.Mp.PerHit * (1 + hero.Stealth * design.Defence.Stealth.MpMultAtFull));
            }
            foreach (var status in statuses) ApplyStatus(enemy, hero.Id, status, actual);
            if (!hero.Active.Any(a => a.Id != "dodge-roll" && a.Runtime.StealthFull.Value == true)) hero.Stealth = 0;
        }
        if (!enemy.Alive) Defeated(enemy, hero);
    }
    private void ApplyStatus(Enemy target, string source, string kind, double damage)
    {
        var definition = design.StatusEffects.Entries.SingleOrDefault(e => e.Key == kind)?.Value;
        if (definition is not { } config) return;
        var alias = Rules.Text(config, "as", kind);
        if (kind == "slow") { target.SlowUntil = Elapsed + Rules.Number(config, "duration-s"); target.SlowMult = Rules.Number(config, "move-mult"); }
        if (alias == "stun" && target.StunUntil <= Elapsed) { target.StunUntil = Elapsed + Rules.Number(config, "duration-s"); CancelSpecial(target); }
        if (alias == "burning") target.Dots.Add(new Dot(source, kind, damage * Rules.Number(config, "pct-of-hit"), Elapsed + Rules.Number(config, "tick-s"), Elapsed + Rules.Number(config, "duration-s"), Rules.Number(config, "tick-s")));

        if (kind == "knockback" && heroes.TryGetValue(source, out var h)) { target.Position = ResolveMove(target.Position, target.Position + (target.Position - h.Position).Horizontal.Normalized * Rules.Number(config, "impulse"), target.Id); CancelSpecial(target); }
    }
    private void TickDots(List<Dot> dots, Action<Dot> hit)
    {
        foreach (var dot in dots.ToArray())
        {
            while (dot.Next <= Math.Min(Elapsed, dot.End)) { hit(dot); dot.Next += dot.Interval; }
            if (dot.Next > dot.End) dots.Remove(dot);
        }
    }
    private bool Hurt(Hero hero, double raw, bool magical, Enemy? source, bool trap = false, bool dot = false, bool poison = false)
    {
        if (!hero.Alive || !trap && !poison && hero.DodgeUntil > Elapsed) return false;
        var damage = dot ? raw : Rules.Mitigate(raw, items.Armor(hero, false), items.Armor(hero, true), magical, design.Combat.ArmorFloor);
        var blocked = false;
        if (!trap && !dot && source is not null && hero.BlockPower > 0 && (hero.Blocking || hero.Active.Any(a => a.Id == "cyclone")))
        {
            if (hero.Active.Any(a => a.Id == "cyclone") || Position.Dot(hero.Facing, (source.Position - hero.Position).Horizontal.Normalized) >= design.Defence.Block.FrontDot)
            {
                damage *= 1 - design.Defence.Block.DamageReduction;
                hero.BlockPower = Math.Max(0, hero.BlockPower - design.Defence.Block.PowerPerHit.GetDouble());
                hero.Mp = Math.Min((double)design.Resources.Mp.Max, hero.Mp + (double)design.Defence.Block.MpPerBlock);
                if (hero.BlockPower == 0) hero.Blocking = false;
                blocked = true;
            }
        }
        foreach (var active in hero.Active.Where(a => a.Id != "dodge-roll")) damage *= active.Runtime.DamageTakenMult.Value ?? 1;
        var absorbed = Math.Min(hero.Absorb, damage); hero.Absorb -= absorbed; damage -= absorbed;
        hero.Hp = Math.Max(0, hero.Hp - damage);
        if (!dot && !trap && !blocked && source is not null && random.NextDouble() < design.Defence.EnemyHit.StunChance && !hero.Active.Any(a => a.Id != "dodge-roll" && a.Runtime.StunImmune.Value == true) && hero.StunUntil <= Elapsed)
            hero.StunUntil = Elapsed + Rules.Number(design.StatusEffects.Entries.Single(e => e.Key == "stun").Value, "duration-s");
        if (!hero.Alive)
        {
            hero.Consumable = null; hero.RespawnAt = Elapsed + design.Combat.Death.RespawnS; hero.Active.Clear(); hero.Dots.Clear(); hero.Climbing = false; hero.Blocking = false; movement.Remove(hero.Id); charges.Remove(hero.Id);
            foreach (var enemy in enemies.Values) { enemy.Threats.Remove(hero.Id); if (enemy.Taunter == hero.Id) enemy.Taunter = null; }
        }
        return !blocked;
    }
    private static double DistanceToSegment(Position point, Position from, Position to)
    {
        var delta = to - from; var denominator = Position.Dot(delta, delta);
        var t = denominator == 0 ? 0 : Math.Clamp(Position.Dot(point - from, delta) / denominator, 0, 1);
        return (point - (from + delta * t)).Length;
    }
}
