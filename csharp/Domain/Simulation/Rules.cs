using System.Numerics;
using System.Text.Json;
using Pixlnd.Domain.Generated;

namespace Pixlnd.Domain.Simulation;

public static class Rules
{
    public static int Power(int level)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        return (int)BigInteger.Min(100, (101 * (BigInteger)level - 81) / (level + (BigInteger)19));
    }

    public static int XpToNext(int level) => (int)(1050 - 1000 / (0.05 * (level - 1) + 1));
    public static double Curve(double power, int rarity = 0) => Math.Pow(2, (1 - 1 / (0.05 * (power - 1) + 1)) * 3 + rarity * 0.25);
    public static double Mitigate(double hit, double armor, double resistance, bool magical, double floor) =>
        Math.Max(hit * floor, hit - (magical ? resistance : armor));
    public static int ItemPower(int sourceLevel, int offset) => Math.Clamp(Power(sourceLevel) + offset, 1, 100);

    internal static readonly JsonSerializerOptions Json = DomainJson.CreateOptions();
    internal static T Copy<T>(T value) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, Json), Json)!;
    internal static JsonElement Element<T>(T value) => JsonSerializer.SerializeToElement(value, Json);
    internal static double Number(JsonElement element, string key, double absent = 0) =>
        element.TryGetProperty(key, out var value) ? value.GetDouble() : absent;
    internal static string Text(JsonElement element, string key, string absent = "") =>
        element.TryGetProperty(key, out var value) ? value.GetString()! : absent;
    internal static bool Flag(JsonElement element, string key) => element.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.True;

    internal static string MaterialFor(WeaponSourceRow weapon)
    {
        var text = weapon.Material.Value!.Value.GetString()!;
        return text.Split('|', ' ', '(')[0];
    }
}

/// <summary>Logical double-precision position; native adapters subtract their local origin.</summary>
public readonly record struct Position(double X, double Y, double Z)
{
    public static Position operator +(Position a, Position b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Position operator -(Position a, Position b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Position operator *(Position a, double s) => new(a.X * s, a.Y * s, a.Z * s);
    public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
    public double HorizontalLength => Math.Sqrt(X * X + Z * Z);
    public Position Normalized => Length > 0 ? this * (1 / Length) : default;
    public Position Horizontal => new(X, 0, Z);
    public bool Finite => double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Z);
    public static double Dot(Position a, Position b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    public override string ToString() => FormattableString.Invariant($"({X:R}, {Y:R}, {Z:R})");
    public List<double> ToList() => [X, Y, Z];
    public static Position From(IReadOnlyList<double> p) => new(p[0], p[1], p[2]);
}

internal static class Seeded
{
    // Stable across runtimes and process hash randomization; seeds never identify mutable worlds.
    internal static ulong Hash(long seed, long x, long z, long salt = 0)
    {
        unchecked
        {
            var h = (ulong)seed ^ ((ulong)x * 0x9e3779b97f4a7c15UL) ^ ((ulong)z * 0xbf58476d1ce4e5b9UL) ^ (ulong)salt;
            h = (h ^ (h >> 30)) * 0xbf58476d1ce4e5b9UL;
            h = (h ^ (h >> 27)) * 0x94d049bb133111ebUL;
            return h ^ (h >> 31);
        }
    }
    internal static double Unit(long seed, long x, long z, long salt = 0) => (Hash(seed, x, z, salt) >> 11) * (1.0 / (1UL << 53));
    internal static double Noise(long seed, double x, double z, long salt = 0)
    {
        var ix = (long)Math.Floor(x); var iz = (long)Math.Floor(z);
        var fx = x - ix; var fz = z - iz;
        fx = fx * fx * (3 - 2 * fx); fz = fz * fz * (3 - 2 * fz);
        var a = Unit(seed, ix, iz, salt); var b = Unit(seed, ix + 1, iz, salt);
        var c = Unit(seed, ix, iz + 1, salt); var d = Unit(seed, ix + 1, iz + 1, salt);
        return (a + (b - a) * fx) * (1 - fz) + (c + (d - c) * fx) * fz;
    }
    internal static double Fbm(long seed, double x, double z, int octaves, double lacunarity, double gain, long salt = 0)
    {
        double sum = 0, weight = 1, total = 0;
        for (var i = 0; i < octaves; i++)
        {
            sum += weight * Noise(seed, x, z, salt + i); total += weight;
            x *= lacunarity; z *= lacunarity; weight *= gain;
        }
        return sum / total;
    }
}
