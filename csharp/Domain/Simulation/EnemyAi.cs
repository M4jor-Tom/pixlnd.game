using Pixlnd.Domain.Generated;

namespace Pixlnd.Domain.Simulation;

public sealed partial class Expedition
{
    private void TickEnemy(Enemy e, double dt)
    {
        if (!e.Alive) return;
        foreach (var (id, threat) in e.Threats.ToArray())
        {
            threat.Value = Math.Max(0, threat.Value - design.Spawns.Ai.ThreatDecayPerS * dt);
            if (threat.Value == 0) e.Threats.Remove(id);
        }
        if (e.TauntUntil <= Elapsed || e.Taunter is not null && !Available(e.Taunter, out _)) e.Taunter = null;
        var party = heroes.Values.Where(h => h.Connected && h.Alive).ToArray();
        if (party.Length == 0 || party.Min(h => (h.Position - e.Position).Length) > design.Spawns.Ai.SimRadius)
        {
            e.SpecialAt += dt; e.RecoveryUntil += dt;
            if (e.Warning is "stomp" or "charge") e.WarningUntil += dt;
            foreach (var dot in e.Dots) { dot.Next += dt; dot.End += dt; }
            if (e.StunUntil > Elapsed - dt) e.StunUntil += dt;
            if (e.SlowUntil > Elapsed - dt) e.SlowUntil += dt;
            return;
        }
        TickDots(e.Dots, dot => { if (heroes.TryGetValue(dot.Source, out var source)) HitEnemy(source, e, dot.Damage, [], true); });
        if (!e.Alive) return;
        if (e.StunUntil > Elapsed) { CancelSpecial(e); return; }
        var home = Position.From(e.Data.Home);
        var protectedVillage = e.Land.Data.Village;
        var village = new Position(protectedVillage.Centre[0], e.Position.Y, protectedVillage.Centre[1]);
        if ((e.Position - home).HorizontalLength > design.Spawns.Ai.Leash || (e.Position - village).HorizontalLength < settlement.NoHostilesWithin) StartReturn(e);
        if (e.Returning)
        {
            var delta = home - e.Position;
            var step = design.Spawns.Ai.Walk * design.Spawns.Ai.ReturnSpeedMult * dt;
            if (delta.Length <= step) { e.Position = home; e.Returning = false; e.Hp = e.MaxHp; }
            else e.Position = NavigateEnemy(e, home, step);
            return;
        }
        var detected = party.Where(h => enemies.Values.Any(m => m.Alive && !m.Returning && m.SiteId == e.SiteId && m.Data.Pack == e.Data.Pack && (h.Position - m.Position).Length <= design.Spawns.Ai.AggroRange * (1 - h.Stealth * design.Defence.Stealth.AggroCut) && Visible(m.Position, h.Position))).ToArray();
        var eligible = party.Where(h => (e.Hostility == SavedHostility.H || e.Hostility == SavedHostility.N && e.Provoked.Contains(h.Id)) && (e.Threats.ContainsKey(h.Id) || detected.Contains(h))).ToArray();
        Hero? target = null;
        if (e.Taunter is not null) target = party.FirstOrDefault(h => h.Id == e.Taunter);
        if (target is null && eligible.Length > 0)
        {
            var max = eligible.Max(h => e.Threats.GetValueOrDefault(h.Id)?.Value ?? 0);
            target = eligible.FirstOrDefault(h => h.Id == e.Target && (e.Threats.GetValueOrDefault(h.Id)?.Value ?? 0) == max);
            if (target is null && max > 0) target = eligible.Where(h => e.Threats.GetValueOrDefault(h.Id)?.Value == max).MinBy(h => e.Threats[h.Id].Order);
            if (target is null)
            {
                var nearest = eligible.Min(h => (h.Position - e.Position).Length);
                var tied = eligible.Where(h => (h.Position - e.Position).Length == nearest).ToArray();
                target = tied[random.Next(tied.Length)];
            }
        }
        var prior = e.Target; e.Target = target?.Id;
        if (target is null) { if (prior is not null) StartReturn(e); else Wander(e, dt); return; }
        if (prior is null) e.SpecialAt = Elapsed + (double)design.InitialEncounters.SpecialProfile.ReadyS;
        if (e.Data.Boss && TickSpecial(e, target, dt)) return;
        if (e.RecoveryUntil > Elapsed) return;
        var deltaTarget = target.Position - e.Position; var distance = deltaTarget.HorizontalLength;
        var role = ProjectileRole(e);
        var melee = e.Data.Role == SavedRole.Melee;
        var range = melee ? design.Combat.EnemyAttack.Reach : role.Range.GetDouble();
        if (e.Warning == "attack")
        {
            if (Elapsed < e.WarningUntil) return;
            e.Warning = null;
            if (Visible(e.Position, target.Position))
            {
                if (melee && distance <= range) Hurt(target, e.Damage, false, e);
                else if (!melee) Fire(e.Id, true, e.Position, (deltaTarget + new Position(0, (HeroHeight(target) - EnemyHeight(e)) / 2, 0)).Normalized, Rules.Element(role.Shot), e.Damage * role.DamageMult.GetDouble(), e.Data.Role == SavedRole.Mage, role.Applies.ToArray());
            }
            e.AttackAt = Elapsed + (melee ? design.Combat.EnemyAttack.CooldownS : role.CooldownS.GetDouble()); return;
        }
        // ponytail: collision-checked straight-line steering; native local detours plug into Navigate.
        if (distance > range || !Visible(e.Position, target.Position))
            e.Position = NavigateEnemy(e, target.Position, design.Spawns.Ai.Chase * (e.SlowUntil > Elapsed ? e.SlowMult : 1) * dt);
        else if (!melee && distance < role.KeepAway)
            e.Position = NavigateEnemy(e, e.Position - deltaTarget.Horizontal.Normalized * design.Spawns.Ai.Walk, design.Spawns.Ai.Walk * (e.SlowUntil > Elapsed ? e.SlowMult : 1) * dt);
        else if (Elapsed >= e.AttackAt)
        {
            e.Warning = "attack"; e.WarningUntil = Elapsed + (melee ? design.Combat.EnemyAttack.WindupS : role.WindupS);
        }
    }
    private readonly Dictionary<string, GeneratorProjectileRole> projectileRoles = [];
    private GeneratorProjectileRole ProjectileRole(Enemy e)
    {
        var key = e.Species + "/" + e.Data.Role;
        if (projectileRoles.TryGetValue(key, out var cached)) return cached;
        var role = Rules.Copy(e.Data.Role == SavedRole.Ranged ? design.CreatureRoles.Ranged : design.CreatureRoles.Mage);
        var patch = design.CreatureRoles.Species.Entries.SingleOrDefault(p => p.Key == e.Species)?.Value;
        if (patch is not null)
        {
            if (patch.Range.Value is { } range) role.Range = range;
            if (patch.KeepAway.Value is { } keep) role.KeepAway = keep;
            if (patch.WindupS.Value is { } windup) role.WindupS = windup;
            if (patch.CooldownS.Value is { } cooldown) role.CooldownS = cooldown;
            if (patch.DamageMult.Value is { } damage) role.DamageMult = damage;
            if (patch.Shot.Value is { } shot) role.Shot = shot;
            if (patch.Applies.Value is { } applies) role.Applies = applies;
        }
        projectileRoles.Add(key, role); return role;
    }

    private void StartReturn(Enemy e)
    {
        if (e.Returning) return;
        e.Returning = true; e.Target = null; e.Taunter = null; CancelSpecial(e);
    }
    private void CancelSpecial(Enemy e)
    {
        if (e.Warning is "stomp" or "charge" || e.Charging)
        {
            e.SpecialAt = Elapsed + (double)design.InitialEncounters.SpecialProfile.CooldownS;
            e.RecoveryUntil = Elapsed + design.InitialEncounters.SpecialProfile.RecoveryS;
        }
        e.Warning = null; e.Charging = false;
    }
    private bool TickSpecial(Enemy e, Hero target, double dt)
    {
        var p = design.InitialEncounters.SpecialProfile; var config = Rules.Element(p);
        var delta = target.Position - e.Position;
        if (e.Charging)
        {
            var next = ResolveMove(e.Position, e.Position + e.ChargeDirection * (double)p.Charge.Speed * dt, e.Id);
            if (!Visible(e.Position, next)) { e.Charging = false; FinishSpecial(e); return true; }
            var hit = heroes.Values.Where(h => h.Connected && h.Alive && DistanceToSegment(h.Position, e.Position, next) <= (double)p.Charge.SweepRadius).OrderBy(h => (h.Position - e.Position).Length).FirstOrDefault();
            var stopped = (next - e.ChargeEnd).HorizontalLength <= (double)p.Charge.Speed * dt || (next - e.Position).HorizontalLength == 0;
            DamageContents(next, (double)p.Charge.SweepRadius, e.Damage * p.Charge.DamageMult, e.Id, shatter: true);
            e.Position = next;
            if (hit is not null) { Hurt(hit, e.Damage * p.Charge.DamageMult, false, e); stopped = true; }
            if (stopped) { e.Charging = false; FinishSpecial(e); }
            return true;
        }
        if (e.Warning is "stomp" or "charge")
        {
            if (!Visible(e.Position, target.Position)) { CancelSpecial(e); return true; }
            if (Elapsed < e.WarningUntil) return true;
            if (e.Warning == "stomp")
            {
                DamageContents(e.Position, (double)p.Stomp.Radius, e.Damage * (double)p.Stomp.DamageMult, e.Id, shatter: true);
                var floor = sites[e.SiteId].Layout.Floor;
                foreach (var h in heroes.Values.Where(h => h.Connected && h.Alive && (h.Position - e.Position).HorizontalLength <= (double)p.Stomp.Radius && h.Position.Y - floor >= (double)p.Stomp.VictimHeight.First && h.Position.Y - floor <= (double)p.Stomp.VictimHeight.Second && Visible(e.Position, h.Position))) Hurt(h, e.Damage * (double)p.Stomp.DamageMult, false, e);
                FinishSpecial(e);
            }
            else { e.Warning = null; e.Charging = true; }
            return true;
        }
        if (Elapsed < e.SpecialAt || !Visible(e.Position, target.Position)) return false;
        var distance = delta.HorizontalLength;
        var starts = e.Data.Special == "stomp" ? distance <= (double)p.Stomp.Radius && Math.Abs(delta.Y) <= (double)p.Stomp.StartHeightDiff : distance > (double)p.Charge.Range.First && distance <= (double)p.Charge.Range.Second && Math.Abs(delta.Y) <= (double)p.Charge.StartHeightDiff;
        if (!starts) return false;
        e.Warning = e.Data.Special; e.WarningUntil = Elapsed + p.WarningS;
        e.ChargeEnd = target.Position; e.ChargeDirection = delta.Horizontal.Normalized; return true;
    }
    private void FinishSpecial(Enemy e)
    {
        e.Warning = null; e.SpecialAt = Elapsed + (double)design.InitialEncounters.SpecialProfile.CooldownS;
        e.RecoveryUntil = Elapsed + design.InitialEncounters.SpecialProfile.RecoveryS;
    }
}
