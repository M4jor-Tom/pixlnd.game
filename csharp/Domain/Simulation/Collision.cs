using Pixlnd.Domain.Generated;

namespace Pixlnd.Domain.Simulation;

public sealed partial class Expedition
{
    public (double Radius, double Height) Capsule(string actor) => heroes.TryGetValue(actor, out var h) ? (HeroRadius(h), HeroHeight(h)) : (EnemyRadius(enemies[actor]), EnemyHeight(enemies[actor]));
    private double EnemyRadius(Enemy e) => EnemyHeight(e) * design.Movement.Hitbox.Normal[0] / design.Movement.Hitbox.Normal[1];
    private double HeroHeight(Hero h) => HeroBox(h)[1];
    private double HeroRadius(Hero h) => HeroBox(h)[0];
    private List<double> HeroBox(Hero h)
    {
        var size = races[h.Data.Race].SizeClass;
        return size switch { SizeClass.Small => design.Movement.Hitbox.Small, SizeClass.Large => design.Movement.Hitbox.Large, _ => design.Movement.Hitbox.Normal };
    }
    public double EnemyHeight(Enemy e)
    {
        if (!e.Data.Boss)
        {
            var category = creatureRows[e.Species].Cat;
            return design.Spawns.SizeByCategory.Entries.Single(c => c.Key == category).Value.GetDouble();
        }
        var b = design.InitialEncounters.BossHeight;
        return b.Base * (b.MinMult + b.Growth * (Math.Clamp(e.Level, 1, (int)b.MaxLevel) - 1) / ((double)b.MaxLevel - 1));
    }
    private static bool CapsuleContact(Position feet, double height, double bodyRadius, Position from, Position to, double shotRadius)
    {
        var low = feet + new Position(0, bodyRadius, 0); var high = feet + new Position(0, height - bodyRadius, 0);
        var u = to - from; var v = high - low; var w = from - low;
        var a = Position.Dot(u, u); var b = Position.Dot(u, v); var c = Position.Dot(v, v); var d = Position.Dot(u, w); var e = Position.Dot(v, w);
        var denominator = a * c - b * b;
        var distance = Math.Min(Math.Min(DistanceToSegment(low, from, to), DistanceToSegment(high, from, to)), Math.Min(DistanceToSegment(from, low, high), DistanceToSegment(to, low, high)));
        if (denominator > 0)
        {
            var s = (b * e - c * d) / denominator; var t = (a * e - b * d) / denominator;
            if (s >= 0 && s <= 1 && t >= 0 && t <= 1) distance = Math.Min(distance, (from + u * s - low - v * t).Length);
        }
        return distance <= bodyRadius + shotRadius;
    }
}
