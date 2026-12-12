using Pixlnd.Domain;
using Pixlnd.Domain.Simulation;
using Pixlnd.Domain.Generated;
using System.Text.Json;

internal static class WorldChecks
{
    internal static void Run(Catalog catalog)
    {
        Check.Require(new Position(1.25, -2, 0).ToString() == "(1.25, -2, 0)" && default(Position).ToString() == "(0, 0, 0)", "Scalar position diagnostics never recurse through normalized/horizontal properties");
        Check.Require(Rules.Power(1) == 1 && Rules.Power(10) == 32 && Rules.Power(100) == 84 && Rules.Power(1981) == 100, "Literal item powers");
        var world = new Expedition(catalog, 26879);
        var land = world.EnsureLand(0, 0);
        Check.Require(land.Plan.Sites.Count == 6, "Six required sites");
        var hero = world.CreateHero("hero-a", "human", "warrior", "Alice");
        Check.Require(world.Enemies.Count == 46 && world.Enemies.Values.Count(e => e.Assignment.Boss) == 7, "46 skeletons, seven bosses");
        Check.Require(hero.Portable.State.Spec == "berserker", "First specialization");
        Check.Require(hero.Portable.State.Bag.Sum(i => (int)i.Count) == 5, "Configured starter potions");
        Check.Require(world.EnsureLand(0, 0) == land && world.Lands.Count == 1, "Sparse land identity");
        var other = new Expedition(catalog, 26879);
        Check.Require(world.Id != other.Id && land.Plan.Village.Height == other.EnsureLand(0, 0).Plan.Village.Height, "Seed is not world identity");
        var count = world.Heroes.Count;
        try { world.CreateHero("bad-race", "merman", "warrior", "Invalid"); } catch (DomainAdmissionException) { }
        Check.Require(world.Heroes.Count == count, "NPC race rejects atomically");
        var playable = catalog.Get<RacesSource>("races").Entries.Where(e => e.Value.Playable).ToArray();
        foreach (var race in playable)
            foreach (var cls in catalog.Get<ClassesSource>("classes").Entries)
                Check.Require(world.CreateHero(race.Key + "-" + cls.Key, race.Key, cls.Key, "Hero").Portable.State.Spec == cls.Value.Specializations[0], "Every race/class starts spec0");
        Check.Require(playable.Length == 8, "Eight playable races");
        var adjacent = world.EnsureLand(1, 0);
        Check.Require(adjacent != land && world.Lands.Count == 2 && world.Enemies.Count == 92, "Second visited land complete and sparse");
        var ocean = (X: -64, Z: -23);
        Check.Require(world.Generator.LandscapeAt(ocean.X, ocean.Z) == "oceans", "Seeded ocean witness");
        var oceanLand = world.EnsureLand(ocean.X, ocean.Z).Plan;
        Check.Require(oceanLand.Village.Hub && oceanLand.Village.Height >= world.Generator.SeaLevel + 4 && oceanLand.Sites.All(s => s.Floor >= world.Generator.SeaLevel + 4), "Ocean village/site islands are dry");
        foreach (var altitude in new[] { -10000.0, 100000.0 })
        {
            var bounded = world.Generator.Constrain(new Position(world.Generator.Minimum - 10, altitude, world.Generator.Maximum + 10));
            Check.Require(world.Generator.InBounds(bounded) && bounded.Y == altitude, "All-altitude outer boundary wall");
        }
        var rejected = false; try { world.EnsureLand(512, 0); } catch (ArgumentOutOfRangeException) { rejected = true; }
        Check.Require(rejected && !world.Lands.ContainsKey((512, 0)), "Outside-world generation rejects atomically");
        SurfaceColumns(world, catalog);
        ContentReadView(catalog);
        var snapshot = world.CaptureCheckpoint();
        Check.Require(JsonSerializer.Serialize(snapshot, DomainJson.CreateOptions()).Length > 0, "Whole populated graph captures");
        Console.WriteLine("World formula, sparse identity, six-site population and hero checks passed.");
    }

    private static void ContentReadView(Catalog catalog)
    {
        var world = new Expedition(catalog, 26879); world.CreateHero("viewer", "human", "warrior", "Viewer");
        var site = world.Sites.Values.First(s => s.Geometry.Family == SavedSiteFamily.Ruins);
        var table = world.ContentObjects.First(o => o.Kind == "table");
        var rubble = world.ContentObjects.First(o => o.Kind == "rubble" && o.Id.StartsWith(site.Id + "/", StringComparison.Ordinal));
        var spikes = world.ContentObjects.First(o => o.Kind == "spikes");
        Check.Require(world.ContentVisible(site.Id, table.Id) && world.ContentVisible(site.Id, rubble.Id) && world.ContentVisible(site.Id, spikes.Id) && world.GetTrapPhase(site.Id, 0) == TrapPhase.Idle, "Native content read view reflects intact props/rubble and trap phase");
        var graph = world.CaptureCheckpoint();
        graph.World.Sites[site.Id].Contents.Props[table.Id].Value.Hp = 0;
        graph.World.Sites[site.Id].Contents.Rubble[rubble.Id].Value.Broken = true;
        graph.World.Sites[site.Id].Contents.Rubble[rubble.Id].Value.RestoreAt = graph.World.Clock + 1;
        var resumed = Expedition.FromCheckpoint(catalog, graph);
        Check.Require(!resumed.ContentVisible(site.Id, table.Id) && !resumed.ContentVisible(site.Id, rubble.Id) && resumed.ContentVisible(site.Id, spikes.Id), "Native content read view hides actual broken props/rubble without cloning or mutating saved state");
    }

    private static void SurfaceColumns(Expedition world, Catalog catalog)
    {
        foreach (var x in new[] { -64.001, -64.0, -0.001, 0.0, 0.999, 64.0 })
            foreach (var z in new[] { -0.001, 0.0, 0.999 })
            {
                var expected = Math.Floor(world.Generator.NaturalHeight(Math.Floor(x), Math.Floor(z)));
                Check.Require(world.HeightAt(x, z) == expected, "Half-open columns preserve negative and zero boundaries");
            }
        var village = world.EnsureLand(0, 0).Plan.Village;
        var settlement = catalog.ReadBound<GeneratorDesignSettlement>("generator-design-settlement", catalog.Generators.Design.Settlement.GetRawText());
        var radius = village.Hub ? (double)catalog.Generators.Design.InitialEncounters.HubSize / 2 : settlement.Radius.GetDouble();
        var witnessed = false;
        for (var step = 1; step < (int)settlement.Blend; step++)
        {
            var x = Math.Floor(village.Centre[0] + radius + step);
            var z = Math.Floor(village.Centre[1]);
            var distance = Math.Max(Math.Abs(x - village.Centre[0]), Math.Abs(z - village.Centre[1]));
            var raw = village.Height + (world.Generator.NaturalHeight(x, z) - village.Height) * (distance - radius) / settlement.Blend;
            if (raw == Math.Floor(raw)) continue;
            witnessed = true;
            Check.Require(world.HeightAt(x + 0.001, z + 0.001) == Math.Floor(raw) && world.HeightAt(x + 0.999, z + 0.999) == Math.Floor(raw), "Fractional village blend becomes one shared voxel top");
        }
        Check.Require(witnessed, "Fractional blend witness actually exercised");
    }
}
