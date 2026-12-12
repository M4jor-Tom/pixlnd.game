using Pixlnd.Domain;
using Pixlnd.Domain.Generated;
using Pixlnd.Domain.Simulation;

internal static class AmbientChecks
{
    internal static void Run(Catalog catalog)
    {
        var world = new Expedition(catalog, 26879); var h = world.CreateHero("ambient-hero", "human", "warrior", "Hero");
        var x = (int)Math.Floor(h.Position.X / 64); var z = (int)Math.Floor(h.Position.Z / 64);
        for (var offset = 2; offset < 20 && !world.Enemies.Values.Any(e => e.SiteId == ""); offset++) world.EnsureZone(x + offset, z);
        var ambient = world.Enemies.Values.Where(e => e.SiteId == "").ToArray();
        Check.Require(ambient.Length > 0 && ambient.All(e => catalog.Get<CreaturesSource>("creatures").Entries.Any(c => c.Key == e.Species)), "Visited zones generate real biome species");
        var count = world.Enemies.Count; world.EnsureZone(x + 2, z); Check.Require(count == world.Enemies.Count, "Zone revisit cannot duplicate packs");
        var e = ambient[0]; var originalHostility = e.Hostility; h.Position = e.Position + new Position(0, 0, 40); var initial = e.Position;
        for (var i = 0; i < 10; i++) world.Advance(0.1);
        Check.Require(e.Position != initial, "Undetected enemies actually wander");
        world.SightBlocked = (_, _) => true; world.SweepBody = (_, from, _) => from;
        h.Position = e.Position + new Position(0, 0, 5); e.Threats[h.Id] = new(20, 0); e.Hostility = SavedHostility.H;
        initial = e.Position; var hp = h.Hp;
        for (var i = 0; i < 30; i++) world.Advance(0.1);
        Check.Require(e.Position == initial && h.Hp == hp, "Server collision/sight seam prevents movement and attacks through a solid wall");
        e.Hostility = originalHostility;
        // Restore the seeded classification after the wall fixture, not arbitrary source mutation.
        world.SightBlocked = null; world.SweepBody = null;
        var saved = world.CaptureCheckpoint();
        var restored = Expedition.FromCheckpoint(catalog, saved);
        Check.Require(restored.Enemies.Values.Count(e => e.SiteId == "") == world.Enemies.Values.Count(e => e.SiteId == "") && restored.Enemies[e.Id].Hp == e.Hp, "Ambient source/incarnation survives generated checkpoint");
        Console.WriteLine("Ambient: seeded biome packs, no revisit reroll, actual idle wandering, obstacle/sight seam and cold incarnation roundtrip passed.");
    }
}
