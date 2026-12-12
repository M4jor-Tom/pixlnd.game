using System.Text.Json;
using Pixlnd.Domain.Generated;

namespace Pixlnd.Domain.Simulation;

public sealed partial class Expedition
{
    public bool UseAbility(string id, string ability)
    {
        if (!CanAct(id, out var h) || !items.Belongs(h, ability) || h.Points(ability) <= 0 || !items.Runtimes.TryGetValue(ability, out var runtime) || h.Cooldown(ability, Elapsed) > 0 || h.Active.Any(a => a.Id == "cyclone" || a.Runtime?.Runtime == AbilityRuntimeKind.Heal)) return false;
        var c = Rules.Element(runtime);
        var needsWeapon = runtime.Runtime is AbilityRuntimeKind.Channel or AbilityRuntimeKind.Projectile || runtime.Strike.IsPresent || (runtime.DamageMult.Value ?? 0) > 0;
        if (needsWeapon && !h.Data.State.Equipment.ContainsKey("main-hand")) return false;
        var costs = c.GetProperty("cost");
        double Cost(string resource, double available)
        {
            if (!costs.TryGetProperty(resource, out var value)) return 0;
            return value.ValueKind == JsonValueKind.String ? available >= design.Abilities.AllMin ? available : double.PositiveInfinity : value.GetDouble();
        }
        var mp = Cost("mp", h.Mp); var stamina = Cost("stamina", h.Stamina);
        if (h.Mp < mp || h.Stamina < stamina) return false;
        h.Consumable = null;
        h.Mp -= mp; h.Stamina -= stamina;
        if (stamina > 0) h.LastDrainAt = Elapsed;
        var effect = 1 + h.Points(ability) * design.SkillPoint.EffectPerPoint;
        var cooldown = Math.Max(design.SkillPoint.CooldownFloor, 1 - h.Points(ability) * design.SkillPoint.CooldownPerPoint);
        h.Cooldowns[ability] = Elapsed + runtime.CooldownS.GetDouble() * cooldown;
        var damage = items.Damage(h);
        if (needsWeapon) damage = Critical(h, damage);
        var dashFacing = h.Facing;
        var statuses = Statuses(ability);
        if (runtime.Runtime == AbilityRuntimeKind.Dash)
        {
            var direction = h.Facing;
            var toward = Rules.Text(c, "toward");
            if (toward == "back") direction *= -1;
            if (toward == "target")
            {
                var target = enemies.Values.Where(e => e.Alive && (e.Position - h.Position).Length <= Rules.Number(c, "range")).MinBy(e => (e.Position - h.Position).Length);
                if (target is not null) direction = (target.Position - h.Position).Horizontal.Normalized;
            }
            if (c.TryGetProperty("throw", out var shot)) Fire(h.Id, false, h.Position, h.AimDirection, shot, damage * Rules.Number(shot, "damage-mult", 1) * effect, h.Data.State.ClassId == "mage", statuses);
            dashFacing = direction;
        }
        else if (runtime.Runtime == AbilityRuntimeKind.Burst)
        {
            Strike(h, h.Position, Rules.Number(c, "radius"), damage * Rules.Number(c, "damage-mult") * effect, statuses);
            if (c.TryGetProperty("taunt-s", out var duration))
                foreach (var e in enemies.Values.Where(e => e.Alive && !e.Returning && (e.Hostility == SavedHostility.H || e.Hostility == SavedHostility.N && e.Provoked.Count > 0) && (e.Position - h.Position).Length <= Rules.Number(c, "radius"))) { e.Taunter = h.Id; e.TauntUntil = Elapsed + duration.GetDouble(); }
        }
        else if (runtime.Runtime == AbilityRuntimeKind.Projectile) Fire(h.Id, false, h.Position, h.AimDirection, c, damage * Rules.Number(c, "damage-mult") * effect, h.Data.State.ClassId == "mage", statuses);
        var durationSeconds = runtime.Runtime == AbilityRuntimeKind.Dash ? Rules.Number(c, "distance") / design.Abilities.DashSpeed.GetDouble() : runtime.Runtime == AbilityRuntimeKind.Heal ? Rules.Number(c, "cast-s") : Rules.Number(c, "duration-s", Rules.Number(c, "heal-over-s"));
        if (runtime.Runtime == AbilityRuntimeKind.Buff) durationSeconds *= effect;
        if (durationSeconds > 0) h.Active.Add(new ActiveAbility(ability, runtime, Elapsed, Elapsed + durationSeconds, h.Position, dashFacing, effect) { BaseDamage = damage });
        else if (Rules.Number(c, "heal-pct") > 0) h.Hp = Math.Min(h.MaxHp, h.Hp + h.MaxHp * Rules.Number(c, "heal-pct") * effect);
        if (Rules.Number(c, "absorb-pct-hp") > 0) h.Absorb = h.MaxHp * Rules.Number(c, "absorb-pct-hp");
        return true;
    }
    private string[] Statuses(string ability) => items.Abilities[ability].Applies.Value is { } applies ? applies.EnumerateArray().Select(e => e.GetString()!).ToArray() : [];

    private void TickAbilities(Hero h, double before, double dt)
    {
        var stealthSource = false;
        foreach (var active in h.Active.Where(a => a.Id != "dodge-roll").ToArray())
        {
            var c = Rules.Element(active.Runtime); var time = Math.Max(0, Math.Min(Elapsed, active.End) - Math.Max(before, active.Start));
            if (active.Runtime.Runtime == AbilityRuntimeKind.Dash)
            {
                h.Position = ResolveMove(h.Position, h.Position + active.Facing * design.Abilities.DashSpeed.GetDouble() * time, h.Id);
                if (Elapsed >= active.End && c.TryGetProperty("strike", out var strike)) Strike(h, h.Position, Rules.Number(strike, "radius"), active.BaseDamage * Rules.Number(strike, "damage-mult") * active.Effect, Statuses(active.Id));
            }
            if (active.Runtime.Runtime == AbilityRuntimeKind.Channel)
            {
                var drain = Rules.Number(c, "drain-per-s"); var affordable = drain == 0 ? time : Math.Min(time, h.Stamina / drain);
                var start = (Math.Max(before, active.Start) - active.Start) * Rules.Number(c, "turns-per-s");
                var end = start + affordable * Rules.Number(c, "turns-per-s");
                h.Stamina = Math.Max(0, h.Stamina - affordable * drain); if (drain > 0) h.LastDrainAt = Elapsed;
                var facingAngle = Math.Atan2(active.Facing.X, active.Facing.Z);
                foreach (var enemy in enemies.Values.Where(e => e.Alive && (e.Position - h.Position).HorizontalLength <= Rules.Number(c, "radius")).ToArray())
                {
                    var delta = enemy.Position - h.Position;
                    var azimuth = (Math.Atan2(delta.X, delta.Z) - facingAngle) / Math.Tau;
                    azimuth = (azimuth % 1 + 1) % 1;
                    var first = Math.Max(0, (int)Math.Ceiling(start - azimuth));
                    for (var revolution = first; azimuth + revolution <= end; revolution++)
                        if (azimuth + revolution >= start && (!active.Contacts.TryGetValue(enemy.Id, out var prior) || prior < revolution))
                        {
                            active.Contacts[enemy.Id] = revolution;
                            HitEnemy(h, enemy, active.BaseDamage * Rules.Number(c, "damage-mult") * active.Effect, Statuses(active.Id));
                        }
                }
                var angle = facingAngle + end * Math.Tau; h.Facing = new(Math.Sin(angle), 0, Math.Cos(angle));
                if (affordable < time || h.Stamina == 0 && drain > 0) active.End = Elapsed;
            }
            if (Rules.Number(c, "stealth-per-s") > 0)
            {
                var still = movement.GetValueOrDefault(h.Id).X == 0 && movement.GetValueOrDefault(h.Id).Z == 0;
                h.Stealth = Math.Min(1, h.Stealth + Rules.Number(c, "stealth-per-s") * time * (still ? design.Defence.Stealth.StillMult : 1)); stealthSource = true;
            }
            if (Rules.Flag(c, "stealth-full")) { h.Stealth = 1; stealthSource = true; }
            if (active.Runtime.Runtime == AbilityRuntimeKind.Heal && Elapsed >= active.End) h.Hp = Math.Min(h.MaxHp, h.Hp + h.MaxHp * Rules.Number(c, "heal-pct") * active.Effect);
            if (Rules.Number(c, "heal-over-s") > 0)
            {
                var target = Math.Clamp((Elapsed - active.Start) / Rules.Number(c, "heal-over-s"), 0, 1);
                h.Hp = Math.Min(h.MaxHp, h.Hp + h.MaxHp * Rules.Number(c, "heal-pct") * active.Effect * (target - active.HealDelivered)); active.HealDelivered = target;
            }
            if (Elapsed >= active.End) { if (active.Runtime.Runtime == AbilityRuntimeKind.Channel && active.Contacts.Count == 0) h.Combo = 0; h.Active.Remove(active); if (active.Runtime.AbsorbPctHp.IsPresent) h.Absorb = 0; }
        }
        if (!stealthSource) h.Stealth = Math.Max(0, h.Stealth - design.Defence.Stealth.DecayPerS * dt);
    }
    private void Fire(string source, bool enemy, Position from, Position direction, JsonElement config, double damage, bool magical, string[] statuses, bool basic = false)
    {
        var height = enemy ? EnemyHeight(enemies[source]) : HeroHeight(heroes[source]);
        from += new Position(0, height / 2, 0);
        var count = (int)Rules.Number(config, "count", 1); var spread = Rules.Number(config, "spread");
        var batch = new AttackBatch(count);
        for (var i = 0; i < count; i++)
        {
            var angle = (i - (count - 1) / 2.0) * spread;
            var aim = new Position(direction.X * Math.Cos(angle) + direction.Z * Math.Sin(angle), direction.Y, direction.Z * Math.Cos(angle) - direction.X * Math.Sin(angle));
            projectiles.Add(new Projectile(Guid.NewGuid().ToString("N"), source, enemy, from, aim * Rules.Number(config, "speed"), damage, magical, Rules.Number(config, "radius"), Rules.Number(config, "gravity"), Elapsed + Rules.Number(config, "life-s"), Rules.Number(config, "splash"), statuses)
            { Basic = basic, Pierce = Rules.Flag(config, "pierce"), Returns = Rules.Flag(config, "return"), Tick = Rules.Number(config, "tick-s"), CreatedAt = Elapsed, Batch = batch });
        }
    }
    private void TickProjectiles(double dt)
    {
        foreach (var p in projectiles.ToArray())
        {
            if (Elapsed >= p.End) { RetireProjectile(p); continue; }
            if (p.Returns && Elapsed >= (p.CreatedAt + p.End) / 2 && heroes.TryGetValue(p.Source, out var owner)) p.Velocity = (owner.Position + new Position(0, HeroHeight(owner) / 2, 0) - p.Position).Normalized * p.Velocity.Length;
            var next = p.Position + p.Velocity * dt; p.Velocity += new Position(0, -p.Gravity * dt, 0);
            var wall = !Visible(p.Position, next) || next.Y < HeightAt(next.X, next.Z) || !Generator.InBounds(next);
            if (p.Enemy)
            {
                var hit = heroes.Values.Where(h => h.Connected && h.Alive && CapsuleContact(h.Position, HeroHeight(h), HeroRadius(h), p.Position, next, p.Radius)).MinBy(h => (h.Position - p.Position).Length);
                if ((wall || hit is not null) && enemies.TryGetValue(p.Source, out var shooter))
                {
                    var centre = hit?.Position ?? next;
                    foreach (var h in heroes.Values.Where(h => h.Connected && h.Alive && (h == hit || p.Splash > 0 && (h.Position - centre).Length <= p.Splash) && Visible(centre, h.Position)))
                    {
                        var hp = h.Hp; var statusesAllowed = Hurt(h, p.Damage, p.Magical, shooter);
                        if (statusesAllowed && h.Hp < hp)
                            foreach (var status in p.Statuses)
                            {
                                var c = design.StatusEffects.Entries.Single(e => e.Key == status).Value;
                                var kind = Rules.Text(c, "as", status);
                                if (kind == "burning") h.Dots.Add(new Dot(p.Source, status, (hp - h.Hp) * Rules.Number(c, "pct-of-hit"), Elapsed + Rules.Number(c, "tick-s"), Elapsed + Rules.Number(c, "duration-s"), Rules.Number(c, "tick-s")));
                                else if (kind == "stun" && h.StunUntil <= Elapsed) h.StunUntil = Elapsed + Rules.Number(c, "duration-s");
                                else if (kind == "slow") { h.SlowUntil = Elapsed + Rules.Number(c, "duration-s"); h.SlowMult = Rules.Number(c, "move-mult"); }
                            }
                    }
                }
                if (hit is not null || wall) RetireProjectile(p);
            }
            else if (heroes.TryGetValue(p.Source, out var h))
            {
                var hit = enemies.Values.Where(e => e.Alive && (!p.Contacts.TryGetValue(e.Id, out var nextContact) || Elapsed >= nextContact) && CapsuleContact(e.Position, EnemyHeight(e), EnemyRadius(e), p.Position, next, p.Radius)).MinBy(e => (e.Position - p.Position).Length);
                if (hit is not null || wall)
                {
                    var centre = hit?.Position ?? next;
                    foreach (var e in enemies.Values.Where(e => e.Alive && (e == hit || p.Splash > 0 && (e.Position - centre).Length <= p.Splash) && Visible(centre, e.Position)).ToArray())
                    {
                        HitEnemy(h, e, p.Damage, p.Statuses, grantResources: !p.Batch.Hit, gainMp: p.Basic); p.Batch.Hit = true;
                        p.Contacts[e.Id] = Elapsed + p.Tick;
                    }
                    if (!p.Pierce || wall) RetireProjectile(p);
                }
            }
            p.Position = next;
        }
    }
    private void RetireProjectile(Projectile p)
    {
        if (!projectiles.Remove(p)) return;
        p.Batch.Outstanding--;
        if (!p.Enemy && p.Batch.Outstanding == 0 && !p.Batch.Hit && heroes.TryGetValue(p.Source, out var h)) h.Combo = 0;
    }

}
