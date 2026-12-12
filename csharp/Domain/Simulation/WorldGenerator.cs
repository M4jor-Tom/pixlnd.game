using System.Globalization;
using System.Collections.Concurrent;
using Pixlnd.Domain.Generated;

namespace Pixlnd.Domain.Simulation;

public sealed class Land
{
    public int X { get; }
    public int Z { get; }
    public string Landscape { get; }
    public double Danger { get; }
    public string VillageName => Data.Village.Name;
    internal SavedLandPlan Data { get; }
    public SavedLandPlan Plan => Rules.Copy(Data);
    internal Land(int x, int z, string landscape, double danger, SavedLandPlan plan) =>
        (X, Z, Landscape, Danger, Data) = (x, z, landscape, danger, plan);
}

/// <summary>Pure sparse geography. Sampling never publishes lands or allocates a world-sized grid.</summary>
public sealed class WorldGenerator
{
    private readonly GeneratorDesign design;
    private readonly GeneratorDesignSettlement settlement;
    private readonly Dictionary<string, LandscapeSourceRow> landscapes;
    private readonly ConcurrentDictionary<(int X, int Z), string> climateCache = [];
    public long Seed { get; }
    public double Minimum => -(double)design.Terrain.LandsPerAxis / 2 * (double)design.Terrain.LandBlocks;
    public double Maximum => -Minimum;
    public int LandSize => (int)design.Terrain.LandBlocks;
    public double SeaLevel => (double)design.Terrain.SeaLevel;

    public WorldGenerator(Catalog catalog, long seed)
    {
        design = catalog.Generators.Design; Seed = seed;
        settlement = catalog.ReadBound<GeneratorDesignSettlement>("generator-design-settlement", design.Settlement.GetRawText());
        landscapes = catalog.Get<LandscapesSource>("landscapes").Entries.ToDictionary(e => e.Key, e => e.Value);
    }

    public bool InBounds(Position p) => p.Finite && p.X >= Minimum && p.X < Maximum && p.Z >= Minimum && p.Z < Maximum;
    public Position Constrain(Position p) => new(Math.Clamp(p.X, Minimum, Math.BitDecrement(Maximum)), p.Y, Math.Clamp(p.Z, Minimum, Math.BitDecrement(Maximum)));
    public (int X, int Z) LandAt(Position p) => ((int)Math.Floor(p.X / LandSize), (int)Math.Floor(p.Z / LandSize));

    public string LandscapeAt(int x, int z) => climateCache.GetOrAdd((x, z), c => ComputeLandscape(c.X, c.Z));

    private string ComputeLandscape(int x, int z)
    {
        var c = design.Climate; var f = c.FieldFrequencyLands;
        double Field(int salt) => Seeded.Fbm(Seed, (x + 0.5) * f, (z + 0.5) * f, (int)c.FieldOctaves, design.Terrain.Heightfield.Lacunarity, design.Terrain.Heightfield.Gain, salt);
        var fields = new Dictionary<string, double> { ["continent"] = Field(100), ["relief"] = Field(200), ["temp"] = Field(300), ["humidity"] = Field(400), ["roll"] = Seeded.Unit(Seed, x, z, 500) };
        foreach (var rule in c.Rules)
            if (Matches(rule.Second, fields)) return rule.First;
        throw new InvalidOperationException("Climate has no matching rule");
    }

    private static bool Matches(string expression, IReadOnlyDictionary<string, double> fields)
    {
        if (expression == "true") return true;
        return expression.Split(" and ", StringSplitOptions.None).All(term =>
        {
            var parts = term.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 3 || !fields.TryGetValue(parts[0], out var value)) throw new InvalidOperationException($"Unsupported climate predicate {expression}");
            var bound = double.Parse(parts[2], CultureInfo.InvariantCulture);
            return parts[1] switch { "<" => value < bound, ">" => value > bound, _ => throw new InvalidOperationException($"Unsupported comparison {parts[1]}") };
        });
    }

    // ponytail: heightfield only; volumetric caves/overhangs remain the final-terrain upgrade.
    public double NaturalHeight(double x, double z)
    {
        var h = design.Terrain.Heightfield;
        var lx = x / LandSize - 0.5; var lz = z / LandSize - 0.5;
        var ix = (int)Math.Floor(lx); var iz = (int)Math.Floor(lz);
        double relief = 0, offset = 0;
        for (var dx = 0; dx <= 1; dx++)
            for (var dz = 0; dz <= 1; dz++)
            {
                var gen = landscapes[LandscapeAt(ix + dx, iz + dz)].Gen.Value!.Value;
                var weight = (dx == 0 ? 1 - (lx - ix) : lx - ix) * (dz == 0 ? 1 - (lz - iz) : lz - iz);
                relief += weight * gen.GetProperty("relief").GetDouble(); offset += weight * gen.GetProperty("base").GetDouble();
            }
        var noise = Seeded.Fbm(Seed, x * h.Frequency, z * h.Frequency, (int)h.Octaves, h.Lacunarity, h.Gain);
        return Math.Floor(Math.Clamp((double)h.Base + offset + (noise * 2 - 1) * (double)h.Amplitude * relief, (double)design.Terrain.Height.Min, (double)design.Terrain.Height.Max));
    }

    public string SurfaceColor(double x, double z)
    {
        var (lx, lz) = LandAt(new(x, 0, z));
        var height = NaturalHeight(x, z);
        if (height >= (double)design.Terrain.SnowAbove) return design.Terrain.SnowColor;
        if (height <= SeaLevel + (double)design.Terrain.BeachAboveSea) return design.Terrain.SandColor;
        return landscapes[LandscapeAt(lx, lz)].Gen.Value!.Value.GetProperty("top").GetString()!;
    }

    public Land Generate(int x, int z)
    {
        var count = (int)design.Terrain.LandsPerAxis;
        if (x < -count / 2 || x >= count / 2 || z < -count / 2 || z >= count / 2) throw new ArgumentOutOfRangeException(nameof(x), "Land outside finite world");
        var landscape = LandscapeAt(x, z);
        var placement = settlement.Placement; var centre = new Position((x + 0.5) * LandSize, 0, (z + 0.5) * LandSize);
        var village = centre; var hub = true;
        var step = (double)placement.SearchStep;
        for (var ring = 0; ring <= (int)placement.SearchRings && hub; ring++)
            for (var side = 0; side < Math.Max(1, ring * 8) && hub; side++)
            {
                var angle = side * Math.Tau / Math.Max(1, ring * 8) + Seeded.Unit(Seed, x, z, 600) * Math.Tau;
                var p = centre + new Position(Math.Cos(angle) * ring * step, 0, Math.Sin(angle) * ring * step);
                if (NaturalHeight(p.X, p.Z) >= SeaLevel + (double)placement.MinAboveSea) { village = p; hub = false; }
            }
        var e = design.InitialEncounters;
        var floor = Math.Max(NaturalHeight(village.X, village.Z), SeaLevel + (double)e.DryAboveSea);
        var names = design.Names.Syllables;
        var name = names[(int)(Seeded.Hash(Seed, x, z, 610) % (ulong)names.Count)] + names[(int)(Seeded.Hash(Seed, x, z, 611) % (ulong)names.Count)];
        var plan = new SavedLandPlan { Village = new SavedVillage { Centre = [village.X, village.Z], Height = floor, Hub = hub, Style = settlement.StyleByLandscape.Entries.Single(e => e.Key == landscape).Value, Name = name, GateWidth = (double)e.Ruins.Door.First, GateOffset = 0, GateIndex = 0 }, Sites = [] };
        var radius = (double)e.DistanceMin + Seeded.Unit(Seed, x, z, 620) * (double)(e.DistanceMax - e.DistanceMin);
        var rotation = Seeded.Unit(Seed, x, z, 621) * Math.Tau;
        for (var i = 0; i < 6; i++)
        {
            var angle = rotation + Math.Tau * i / 6;
            var p = village + new Position(Math.Cos(angle) * radius, 0, Math.Sin(angle) * radius);
            plan.Sites.Add(BuildSite(p, i, (long)(Seeded.Hash(Seed, x, z, 630 + i) & long.MaxValue)));
        }
        foreach (var site in plan.Sites)
        {
            foreach (var v in site.Volumes)
                if (!InBounds(new(v[0], 0, v[2])) || !InBounds(new(v[0] + v[3], 0, v[2] + v[5]))) throw new InvalidOperationException("Required site exceeds world bounds");
            if ((new Position(site.Centre[0], 0, site.Centre[1]) - village).Length < (double)e.DistanceMin) throw new InvalidOperationException("Required village distance failed");
        }
        for (var a = 0; a < plan.Sites.Count; a++)
            for (var b = a + 1; b < plan.Sites.Count; b++)
                if ((new Position(plan.Sites[a].Centre[0], 0, plan.Sites[a].Centre[1]) - new Position(plan.Sites[b].Centre[0], 0, plan.Sites[b].Centre[1])).Length < (double)e.Separation) throw new InvalidOperationException("Required site separation failed");
        var roll = Seeded.Unit(Seed, x, z, 640); var weights = design.EnemyLevel.TierWeights; var tiers = design.EnemyLevel.DangerTiers;
        var danger = roll < weights.Safe ? tiers.Safe : roll < weights.Safe + weights.Normal ? tiers.Normal : tiers.Dangerous;
        return new Land(x, z, landscape, danger, plan);
    }

    private SavedSiteLayout BuildSite(Position p, int index, long seed)
    {
        var e = design.InitialEncounters; var family = index == 0 ? SavedSiteFamily.Ruins : index == 1 ? SavedSiteFamily.Camp : SavedSiteFamily.Supplier;
        var floor = Math.Max(NaturalHeight(p.X, p.Z), SeaLevel + (double)e.DryAboveSea);
        var s = new SavedSiteLayout { Family = family, Ordinal = index, Centre = [p.X, p.Z], Floor = floor, Turn = 0, Components = [], Volumes = [], Assignments = [], Entry = [p.X, p.Z] };
        var below = family == SavedSiteFamily.Ruins ? (double)e.Ruins.Occupancy.First : family == SavedSiteFamily.Camp ? (double)e.Camp.Occupancy.First : (double)e.Supplier.Occupancy.First;
        var above = family == SavedSiteFamily.Ruins ? (double)e.Ruins.Occupancy.Second : family == SavedSiteFamily.Camp ? (double)e.Camp.Occupancy.Second : (double)e.Supplier.Occupancy.Second;
        void Component(double cx, double cz, double width, double depth)
        {
            s.Components.Add([p.X + cx - width / 2, p.Z + cz - depth / 2, width, depth]);
            s.Volumes.Add([p.X + cx - width / 2, floor + below, p.Z + cz - depth / 2, width, above - below, depth]);
        }
        void Pack(int ordinal, int tier, Position home, bool boss = false)
        {
            var roll = Seeded.Unit(seed, ordinal, 0); var weights = e.RoleWeights;
            var role = roll < weights.Melee ? SavedRole.Melee : roll < weights.Melee + weights.Ranged ? SavedRole.Ranged : SavedRole.Mage;
            for (var member = 0; member < (boss ? 1 : (int)e.PackSize); member++)
            {
                var at = home + new Position(boss ? 0 : (member - ((int)e.PackSize - 1) / 2.0) * (double)e.Ruins.Door.First, 0, 0);
                s.Assignments.Add(new SavedAssignment { Key = $"{ordinal}-{member}", Pack = $"{ordinal}", Role = role, Tier = tier, Boss = boss, Home = at.ToList(), Seed = Seeded.Hash(seed, ordinal, member) & long.MaxValue, Special = boss ? (Seeded.Unit(seed, ordinal, 1) < e.BossSpecials.Stomp ? "stomp" : "charge") : "", Spirit = boss && family == SavedSiteFamily.Ruins ? new[] { "spirit-fire", "spirit-unholy", "spirit-ice", "spirit-wind" }[(int)(Seeded.Hash(seed, ordinal, 2) % 4)] : "" });
            }
        }
        if (family == SavedSiteFamily.Ruins)
        {
            var r = e.Ruins; var w = (double)r.Room.First; var d = (double)r.Room.Second; var corridor = (double)r.Corridor.Second;
            var start = -(double)r.Bounds.Second / 2;
            Component(0, start + (double)r.Court.Second / 2, (double)r.Court.First, (double)r.Court.Second);
            var at = start + (double)r.Court.Second;
            Component(0, at + (double)r.Passage.Second / 2, (double)r.Passage.First, (double)r.Passage.Second); at += (double)r.Passage.Second;
            var tiers = new[] { (int)r.PackTiers.First, (int)r.PackTiers.Second, (int)r.PackTiers.Third };
            for (var room = 0; room < tiers.Length; room++)
            {
                var cz = at + d / 2; Component(0, cz, w, d); Pack(room, tiers[room], new(p.X, floor, p.Z + cz));
                if (room > 0) Pack(10 + room, tiers[room], new(p.X, floor, p.Z + cz + d / 4), true);
                if (room == 1) Component(w / 2 + (double)r.Alcove.First / 2, cz, (double)r.Alcove.First, (double)r.Alcove.Second);
                at += d;
                if (room < tiers.Length - 1) { Component(0, at + corridor / 2, (double)r.Corridor.First, corridor); at += corridor; }
            }
            s.Entry = [p.X, p.Z + start];
        }
        else
        {
            var size = family == SavedSiteFamily.Camp ? (double)e.Camp.Size : (double)e.Supplier.Size;
            var tier = family == SavedSiteFamily.Camp ? (int)e.Camp.Tier : (int)e.Supplier.Tiers[index - 2];
            var packs = family == SavedSiteFamily.Camp ? (int)e.Camp.Packs : (int)e.Supplier.Packs;
            Component(0, 0, size, size); s.Tier = new(Rules.Element(tier)); s.Entry = [p.X, p.Z - size / 2];
            for (var pack = 0; pack < packs; pack++) Pack(pack, tier, new(p.X + (pack == 0 ? -1 : 1) * size / 4, floor, p.Z));
            Pack(10, tier, new(p.X, floor, p.Z + size / 4), true);
            if (family == SavedSiteFamily.Supplier) s.Captive = new(Rules.Element(new[] { p.X, floor, p.Z }));
        }
        return s;
    }
}
