namespace Pixlnd.Domain.Simulation;

public readonly record struct WallContact(Position Normal, double DistanceBeyondCapsule);

public readonly record struct MovementIntent(double X, double Z, bool Sprint = false, bool Jump = false, bool JumpHeld = false, double SwimVertical = 0);

public sealed partial class Expedition
{
    private readonly Dictionary<string, MovementIntent> movement = [];
    public Func<string, Position, Position, double, WallContact?>? ProbeWall { get; set; }

    private bool QualifyingWall(Hero h)
    {
        var reach = design.Movement.Climb.Reach;
        if (ProbeWall is not null)
        {
            var contact = ProbeWall(h.Id, h.Position, h.Facing, reach);
            return contact is { } wall && wall.Normal.Finite && Math.Abs(wall.Normal.Y) <= design.Movement.Climb.MaxNormalY && wall.DistanceBeyondCapsule >= 0 && wall.DistanceBeyondCapsule <= reach;
        }
        var probe = h.Position + h.Facing * (reach + HeroRadius(h));
        return HeightAt(probe.X, probe.Z) > h.Position.Y + design.Movement.StepUp;
    }

    public bool Move(string id, MovementIntent intent)
    {
        if (!CanAct(id, out _) || !double.IsFinite(intent.X) || !double.IsFinite(intent.Z) || !double.IsFinite(intent.SwimVertical) || Math.Abs(intent.SwimVertical) > 1 || intent.X * intent.X + intent.Z * intent.Z > 1.000001) return false;
        movement[id] = intent; return true;
    }
    public bool Face(string id, double x, double z)
    {
        if (!CanAct(id, out var h) || !double.IsFinite(x) || !double.IsFinite(z) || x * x + z * z <= 0) return false;
        h.Facing = new Position(x, 0, z).Normalized; h.AimDirection = h.Facing; return true;
    }
    public bool Aim(string id, Position direction)
    {
        if (!CanAct(id, out var h) || !direction.Finite || direction.Length == 0) return false;
        h.AimDirection = direction.Normalized;
        if (direction.HorizontalLength > 0) h.Facing = direction.Horizontal.Normalized;
        return true;
    }
    public bool Climb(string id, bool attached)
    {
        if (!CanAct(id, out var h)) return false;
        if (!attached) { h.Climbing = false; return true; }
        if (h.Stamina <= 0) return false;
        if (!QualifyingWall(h)) return false;
        h.Climbing = true; h.Velocity = default; return true;
    }
    public bool Block(string id, bool active)
    {
        if (!CanAct(id, out var h)) return false;
        if (!active) { h.Blocking = false; return true; }
        var equipment = h.Data.State.Equipment;
        if (h.BlockPower <= 0 || !(equipment.TryGetValue("off-hand", out var off) && off.Item.Subtype == "shield" || h.Data.State.Spec == "guardian" && equipment.Values.Any(e => e.Item.Type == "weapon"))) return false;
        h.Blocking = true; return true;
    }
    public bool Dodge(string id, double x, double z)
    {
        if (!CanAct(id, out var h) || h.Blocking || h.Active.Any(a => a.Id == "cyclone") || !double.IsFinite(x) || !double.IsFinite(z)) return false;
        var d = design.Defence.Dodge;
        if (h.Stamina < (double)d.Stamina || h.Cooldown("dodge-roll", Elapsed) > 0) return false;
        var direction = new Position(x, 0, z).Normalized;
        if (direction.Length == 0) return false;
        h.Consumable = null; h.NoFallDamage = true;
        h.Stamina -= (double)d.Stamina; h.LastDrainAt = Elapsed; h.DodgeUntil = Elapsed + d.IframeS;
        h.Cooldowns["dodge-roll"] = Elapsed + d.DurationS.GetDouble() + d.CooldownS;
        h.Velocity = direction * (d.Distance.GetDouble() / d.DurationS.GetDouble());
        h.Active.Add(new ActiveAbility("dodge-roll", null!, Elapsed, Elapsed + d.DurationS.GetDouble(), h.Position, direction, 1));
        if (h.Data.State.Spec == "ninja") { h.NextCrit = true; h.Mp = Math.Min((double)design.Resources.Mp.Max, h.Mp + Rules.Number(Rules.Element(d.OnDodge.Entries.Single(e => e.Key == "elusiveness").Value), "mp")); }
        if (h.Data.State.Spec == "assassin") h.Stealth = Math.Min(1, h.Stealth + Rules.Number(Rules.Element(d.OnDodge.Entries.Single(e => e.Key == "way-of-the-shadows").Value), "stealth"));
        return true;
    }
    private void TickHero(Hero h, double before, double dt)
    {
        if (!h.Alive)
        {
            if (Elapsed >= h.RespawnAt)
            {
                h.Position = h.Respawn; h.Velocity = default; h.Grounded = true;
                items.Recalculate(h); h.Hp = h.MaxHp; h.Stamina = (double)design.Movement.Stamina.Max; h.Mp = (double)design.Resources.Mp.Max;
            }
            return;
        }
        TickDots(h.Dots, dot => Hurt(h, dot.Damage, dot.Kind == "burning", null, dot: true, poison: dot.Kind == "poison"));
        if (!h.Alive) return;
        if (h.Data.State.ClassId == "mage") h.Mp = Math.Min((double)design.Resources.Mp.Max, h.Mp + design.Resources.Mp.MageRegenPerS * dt);
        var maxBlock = design.Defence.Block.Max.GetDouble() * (h.Data.State.Spec == "guardian" ? design.Defence.Block.GuardianMult : 1);
        if (!h.Blocking) h.BlockPower = Math.Min(maxBlock, h.BlockPower + design.Defence.Block.RegenPerS * (h.Active.Any(a => a.Id == "cyclone") ? (double)design.Defence.Block.CycloneRegenMult : 1) * dt);
        if (!h.Climbing && !h.Active.Any(a => a.Id != "dodge-roll" && a.Runtime.Runtime == Pixlnd.Domain.Generated.AbilityRuntimeKind.Channel) && !(movement.GetValueOrDefault(h.Id).Sprint && (movement.GetValueOrDefault(h.Id).X != 0 || movement.GetValueOrDefault(h.Id).Z != 0)) && Elapsed - h.LastDrainAt >= design.Movement.Stamina.RegenDelayS) h.Stamina = Math.Min((double)design.Movement.Stamina.Max, h.Stamina + (design.Movement.Stamina.Regen + items.RolledStat(h, "regeneration")) * dt);
        if (Elapsed - h.ComboAt >= design.Combat.Combo.ExpireS) h.Combo = 0;
        if (h.StunUntil > Elapsed)
        {
            h.Consumable = null; h.Climbing = false; h.Blocking = false; charges.Remove(h.Id);
            h.Active.RemoveAll(a => a.Id == "dodge-roll" || a.Runtime.Runtime is Pixlnd.Domain.Generated.AbilityRuntimeKind.Channel or Pixlnd.Domain.Generated.AbilityRuntimeKind.Heal or Pixlnd.Domain.Generated.AbilityRuntimeKind.Dash);
        }
        TickConsumable(h, dt);
        var wasDashing = h.Active.Any(a => a.Id != "dodge-roll" && a.Runtime.Runtime == Pixlnd.Domain.Generated.AbilityRuntimeKind.Dash);
        TickAbilities(h, before, dt);
        if (wasDashing) return;
        if (!h.Alive) return;
        var dodge = h.Active.FirstOrDefault(a => a.Id == "dodge-roll");
        if (dodge is not null)
        {
            h.Position = ResolveMove(h.Position, h.Position + h.Velocity * Math.Min(dt, Math.Max(0, dodge.End - before)), h.Id);
            if (Elapsed >= dodge.End) { h.Active.Remove(dodge); h.Velocity = default; }
            return;
        }
        var intent = h.StunUntil > Elapsed ? default : movement.GetValueOrDefault(h.Id);
        var direction = new Position(intent.X, 0, intent.Z);
        if (intent.Jump) movement[h.Id] = intent with { Jump = false };
        var m = design.Movement; var swimming = h.Position.Y < Generator.SeaLevel && HeightAt(h.Position.X, h.Position.Z) < Generator.SeaLevel;
        var speed = m.Walk * (h.SlowUntil > Elapsed ? h.SlowMult : 1);
        foreach (var a in h.Active.Where(a => a.Id != "dodge-roll")) speed *= a.Runtime.MoveMult.Value ?? 1;
        if (h.Blocking) speed *= design.Defence.Block.MoveMult;
        if (swimming) speed *= m.SwimMult;
        if (intent.Sprint && direction.Length > 0 && h.Stamina > 0 && !swimming && !h.Climbing)
        {
            speed *= 1 + (m.SprintMult - 1) * Math.Min(1, h.Stamina / (m.Stamina.SprintDrain * dt)); h.Stamina = Math.Max(0, h.Stamina - m.Stamina.SprintDrain * dt); h.LastDrainAt = Elapsed;
        }
        var vertical = h.Velocity.Y;
        if (h.Climbing && (intent.Jump || !QualifyingWall(h)))
        {
            h.Climbing = false;
            if (intent.Jump) { vertical = Math.Sqrt(2 * m.Gravity * m.JumpHeight.Hold); h.Grounded = false; }
        }
        if (h.Climbing)
        {
            var cost = m.Climb.StaminaPerS / (1 + m.Climb.DrainPerPoint * h.Points("climbing"));
            if (h.Data.KeyItems.Contains("spikes")) cost *= m.Climb.SpikesMult;
            var affordable = Math.Min(dt, h.Stamina / cost); h.Stamina = Math.Max(0, h.Stamina - affordable * cost); h.LastDrainAt = Elapsed;
            var lateral = new Position(h.Facing.Z, 0, -h.Facing.X) * Position.Dot(direction, new Position(h.Facing.Z, 0, -h.Facing.X));
            var climb = lateral + new Position(0, intent.SwimVertical, 0);
            if (climb.Length > 1) climb = climb.Normalized;
            h.Position = ResolveMove(h.Position, h.Position + climb * m.Climb.Speed.GetDouble() * affordable, h.Id);
            if (h.Stamina <= 0) h.Climbing = false;
            return;
        }
        if (swimming) vertical = intent.SwimVertical * m.SwimVertical;
        else if (intent.Jump && h.Grounded)
        {
            vertical = Math.Sqrt(2 * m.Gravity * m.JumpHeight.Hold); h.Grounded = false;
        }
        else if (!h.Grounded)
        {
            if (!intent.JumpHeld) vertical = Math.Min(vertical, Math.Sqrt(2 * m.Gravity * m.JumpHeight.Tap));
            vertical -= m.Gravity * dt;
        }
        var next = h.Position + new Position(direction.X * speed, vertical, direction.Z * speed) * dt;
        var ground = HeightAt(next.X, next.Z);
        if (ground > h.Position.Y + m.StepUp && next.Y < ground) { next = next with { X = h.Position.X, Z = h.Position.Z }; ground = HeightAt(next.X, next.Z); }
        if (next.Y <= ground)
        {
            if (!h.Grounded && !swimming && !h.NoFallDamage)
            {
                var fall = h.FallFrom - ground - (double)m.FallDamage.FromBlocks;
                if (fall > 0) Hurt(h, h.MaxHp * (double)m.FallDamage.PctMaxHpPerBlock / 100 * fall, false, null, dot: true);
            }
            next = next with { Y = ground }; vertical = 0; h.Grounded = true; h.NoFallDamage = false; h.FallFrom = ground;
        }
        else { h.FallFrom = Math.Max(h.FallFrom, next.Y); h.Grounded = false; }
        h.Position = ResolveMove(h.Position, next, h.Id); h.Velocity = new(0, vertical, 0);
        var coordinate = Generator.LandAt(h.Position); EnsureLand(coordinate.X, coordinate.Z);
        EnsureZone((int)Math.Floor(h.Position.X / (double)design.Terrain.ZoneBlocks), (int)Math.Floor(h.Position.Z / (double)design.Terrain.ZoneBlocks));
    }
    private Position ResolveMove(Position from, Position to, string actor)
    {
        var bounded = Generator.Constrain(to);
        var result = SweepBody is null ? bounded : SweepBody(actor, from, bounded);
        if (!result.Finite) throw new InvalidOperationException("Server collision adapter returned a nonfinite position");
        return Generator.Constrain(result);
    }
}
