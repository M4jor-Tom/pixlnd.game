using System.Text.Json;
using Pixlnd.Domain;
using Pixlnd.Domain.Generated;
using Pixlnd.Domain.Simulation;

internal static class EncounterChecks
{
    internal static void Run(Catalog catalog)
    {
        var world = new Expedition(catalog, 26879);
        var a = world.CreateHero("encounter-a", "human", "warrior", "Alice");
        var b = world.CreateHero("encounter-b", "elf", "mage", "Bob");
        var checkpoint = world.CaptureCheckpoint();
        var restored = Expedition.FromCheckpoint(catalog, checkpoint);
        Check.Require(restored.Id == world.Id && restored.Elapsed == world.Elapsed && restored.Clock == world.Clock && restored.Heroes.Count == 2 && restored.Enemies.Count == 46, "Generated cold simulation roundtrip");
        Check.Require(restored.Heroes.Values.All(h => !h.Connected && h.Hp == h.MaxHp), "Restore disconnects/refills without portable combat state");
        checkpoint.World.Lands["0,0"].Value.Village.Height++;
        Check.Reject(() => Expedition.FromCheckpoint(catalog, checkpoint), "altered generated geography");
        var site = world.Sites.Values.First(s => s.Geometry.Family == SavedSiteFamily.Camp);
        var target = world.Enemies.Values.First(e => e.SiteId == site.Id);
        a.Position = target.Position - new Position(0, 0, 2.5); world.Face(a.Id, 0, 1);
        Check.Require(world.Attack(a.Id), "Melee begins authoritative encounter");
        checkpoint = world.CaptureCheckpoint(); restored = Expedition.FromCheckpoint(catalog, checkpoint);
        Check.Require(restored.Enemies[target.Id].Hp == target.Hp && restored.Enemies[target.Id].Threat[a.Id] == target.Threat[a.Id], "Survivor HP and fractional threat retained");
        target.Provoked.Add(a.Id); // Admitted site combat graph must retain this field just like ambient mobs.
        restored = Expedition.FromCheckpoint(catalog, world.CaptureCheckpoint());
        Check.Require(restored.Enemies[target.Id].Provoked.Contains(a.Id), "Saved site provocation survives restore");
        a.Data.State.Level = 1981;
        a.Data.State.Bag.Add(ItemRules.Item("weapon", "greatsword", "iron", 100, 4));
        Check.Require(world.Equip(a.Id, a.Data.State.Bag.Count - 1, "main-hand"), "Fixture legal high-power weapon");
        foreach (var e in world.Enemies.Values.Where(e => e.SiteId == site.Id)) e.StunUntil = 100000;
        foreach (var e in world.Enemies.Values.Where(e => e.SiteId == site.Id).ToArray())
        {
            a.Position = e.Position - new Position(0, 0, 2.5); world.Face(a.Id, 0, 1); a.AttackAt = 0;
            for (var hit = 0; e.Alive && hit < 20; hit++) { a.AttackAt = 0; Check.Require(world.Attack(a.Id), "Authoritative designated kill"); }
        }
        Check.Require(site.Cleared && site.Completed, "Camp completes only after all designated enemies die");
        Check.Require(world.RewardReceipts.Count(r => r.StartsWith("mission/" + site.Id + "/", StringComparison.Ordinal)) == 1, "Once-only shared mission package");
        var drop = world.Drops.Values.First(d => d.Receipt.StartsWith("mission/" + site.Id + "/", StringComparison.Ordinal) && d.Coins > 0);
        a.Position = b.Position = drop.Position;
        var coins = a.Data.State.Coins;
        Check.Require(world.Pickup(a.Id, drop.Id) && !world.Pickup(b.Id, drop.Id) && a.Data.State.Coins > coins, "One shared pickup winner");
        checkpoint = world.CaptureCheckpoint(); checkpoint.World.Clock = 86400 - 1;
        restored = Expedition.FromCheckpoint(catalog, checkpoint); restored.SetConnected(a.Id, true); restored.SetConnected(b.Id, true);
        var sameSite = restored.Sites[site.Id]; var hpSurvivor = restored.Enemies.Values.First(e => e.SiteId != site.Id).Hp;
        restored.Advance(0.2);
        Check.Require(sameSite.PendingRefresh && restored.Enemies.Values.Where(e => e.SiteId == site.Id).All(e => !e.Alive), "Occupied midnight defers dead members");
        Check.Require(restored.Enemies.Values.First(e => e.SiteId != site.Id).Hp == hpSurvivor, "Midnight does not heal/replace living enemies");
        restored.Heroes[a.Id].Position = restored.Heroes[a.Id].Respawn; restored.Heroes[b.Id].Position = restored.Heroes[b.Id].Respawn;
        restored.Advance(0.1);
        Check.Require(!sameSite.PendingRefresh && sameSite.Cycle == 1 && restored.Enemies.Values.Where(e => e.SiteId == site.Id).All(e => e.Alive), "Last exit safely renews designated dead members");
        CheckRescue(catalog, world, a, b);
        CheckTrapsAndServices(catalog, world, a, b);
        CheckDeath(catalog);
        Console.WriteLine("Encounters: generated checkpoint roundtrip/current-geography rejection, survivor threat, actual camp kills, shared pickup, once-only rewards and occupied midnight deferral passed.");
    }

    private static void CheckRescue(Catalog catalog, Expedition world, Hero a, Hero b)
    {
        var rescue = world.Sites.Values.First(s => s.Layout.Family == SavedSiteFamily.Supplier);
        foreach (var e in world.Enemies.Values.Where(e => e.SiteId == rescue.Id).ToArray())
        {
            e.StunUntil = 100000; a.Position = e.Position - new Position(0, 0, 2.5); world.Face(a.Id, 0, 1);
            for (var hit = 0; e.Alive && hit < 20; hit++) { a.AttackAt = 0; Check.Require(world.Attack(a.Id), "Real rescue kill"); }
        }
        Check.Require(rescue.Cleared && !rescue.Completed, "Rescue guards clear before captive conversation");
        a.Position = a.Respawn; b.Position = b.Respawn;
        world.Advance(0.1);
        Check.Require(!rescue.Completed && world.SupplierCeiling(0, 0) == 0 && !world.RewardReceipts.Any(r => r.StartsWith("mission/" + rescue.Id + "/", StringComparison.Ordinal)), "Leaving cleared supplier cannot free captive or issue mission rewards");
        var unfreed = Expedition.FromCheckpoint(catalog, world.CaptureCheckpoint());
        unfreed.SetConnected(a.Id, true); unfreed.Advance(0.1);
        Check.Require(!unfreed.Sites[rescue.Id].Completed && unfreed.SupplierCeiling(0, 0) == 0 && !unfreed.RewardReceipts.Any(r => r.StartsWith("mission/" + rescue.Id + "/", StringComparison.Ordinal)), "Reloading cleared supplier cannot free captive or issue mission rewards");
        var resumedHero = unfreed.Heroes[a.Id];
        resumedHero.Position = Position.From(rescue.Layout.Captive.Value!.Value.EnumerateArray().Select(v => v.GetDouble()).ToList());
        Check.Require(unfreed.FreeCaptive(a.Id, rescue.Id), "Explicit freeing remains available after unfreed reload");
        var afterFree = unfreed.CaptureCheckpoint();
        Check.Require(afterFree.World.Sites[rescue.Id].Rewards.Values.Single(r => r.Source.StartsWith("mission/", StringComparison.Ordinal)).ClassId.Value!.Value.GetString() == rescue.RewardClass, "Death-time mission class survives reload before captive interaction");
        a.Position = new(rescue.Layout.Centre[0], rescue.Layout.Floor, rescue.Layout.Centre[1]);
        Check.Require(world.FreeCaptive(a.Id, rescue.Id) && !world.FreeCaptive(a.Id, rescue.Id) && world.SupplierCeiling(0, 0) == 1, "Once-only rescue raises shared ceiling");
        var saved = world.CaptureCheckpoint(); saved.World.Clock = 86400 - 1;
        var restored = Expedition.FromCheckpoint(catalog, saved); restored.SetConnected(a.Id, true); restored.SetConnected(b.Id, true);
        restored.Heroes[a.Id].Position = restored.Heroes[a.Id].Respawn; restored.Heroes[b.Id].Position = restored.Heroes[b.Id].Respawn;
        restored.Advance(0.2);
        Check.Require(restored.Sites[rescue.Id].Completed && restored.SupplierCeiling(0, 0) == 1 && restored.Enemies.Values.Where(e => e.SiteId == rescue.Id).All(e => !e.Alive), "Completed rescue never regenerates on restart/midnight");
    }

    private static void CheckDeath(Catalog catalog)
    {
        var world = new Expedition(catalog, 26879); var h = world.CreateHero("death", "human", "warrior", "Hero");
        var original = JsonSerializer.Serialize(h.Portable, DomainJson.CreateOptions()); h.Hp = 1;
        h.Position = world.ContentObjects.First(o => o.Kind == "spikes").Position;
        foreach (var enemy in world.Enemies.Values) enemy.StunUntil = 100000;
        for (var i = 0; i < 12; i++) world.Advance(0.1);
        Check.Require(!h.Alive, "Real trap damage kills player");
        for (var i = 0; i < 25; i++) world.Advance(0.1);
        Check.Require(h.Alive && h.Hp == h.MaxHp && h.Position == h.Respawn && JsonSerializer.Serialize(h.Portable, DomainJson.CreateOptions()) == original, "Timed respawn preserves exact portable possessions/XP");
    }

    private static void CheckTrapsAndServices(Catalog catalog, Expedition world, Hero a, Hero b)
    {
        var trap = world.ContentObjects.First(o => o.Kind == "spikes");
        a.Position = trap.Position; a.Hp = a.MaxHp; a.DodgeUntil = world.Elapsed + 100; a.Blocking = true;
        foreach (var enemy in world.Enemies.Values) enemy.StunUntil = 100000;
        var hp = a.Hp;
        for (var i = 0; i < 12; i++) world.Advance(0.1);
        Check.Require(a.Hp < hp, "Physical spike damage bypasses dodge/block");
        var after = a.Hp; world.Advance(0.1); Check.Require(a.Hp == after, "Activation hits player only once");
        var table = world.ContentObjects.First(o => o.Kind == "table");
        Check.Require(world.Drops.Values.Any(d => d.Receipt.StartsWith("furnishing/" + table.Id, StringComparison.Ordinal)), "Tables issue independent loose contents");
        var inn = world.Services(0, 0).Single(s => s.Service == "inn"); a.Position = b.Position = inn.Position;
        Check.Require(world.Recover(a.Id) && a.Hp == a.MaxHp && a.Respawn == inn.Position, "Free recovery and spawn");
        var checkpoint = world.CaptureCheckpoint(); checkpoint.World.Clock = 22 * 3600;
        var sleeping = Expedition.FromCheckpoint(catalog, checkpoint); sleeping.SetConnected(a.Id, true); sleeping.SetConnected(b.Id, true);
        var h = sleeping.Heroes[a.Id]; h.Data.State.Coins = 20;
        var proposal = sleeping.ProposeSleep(a.Id)!;
        Check.Require(proposal is not null && sleeping.ConsentSleep(a.Id, proposal, true) && sleeping.Clock == 22 * 3600, "No implicit party consent");
        Check.Require(sleeping.ConsentSleep(b.Id, proposal!, true) && sleeping.Clock == 7 * 3600 && h.Data.State.Coins == 10, "Unanimous shared skip charges once");
        checkpoint = sleeping.CaptureCheckpoint(); checkpoint.World.Clock = 22 * 3600;
        sleeping = Expedition.FromCheckpoint(catalog, checkpoint); sleeping.SetConnected(a.Id, true); sleeping.SetConnected(b.Id, true);
        proposal = sleeping.ProposeSleep(a.Id)!; sleeping.SetConnected(b.Id, false);
        Check.Require(sleeping.PendingSleep is null && sleeping.Heroes[a.Id].Data.State.Coins == 10, "Membership cancels without fee");
        var vendor = world.Services(0, 0).Single(s => s.Service == "weapon-shop"); a.Position = b.Position = vendor.Position; a.Data.State.Coins = b.Data.State.Coins = 100000;
        var offers = world.Shop(a.Id, "weapon-shop");
        Check.Require(offers.Count == 8 && offers[0].Id == world.Shop(b.Id, "weapon-shop")[0].Id, "Shared persistent vendor stock");
        Check.Require(world.Buy(a.Id, "weapon-shop", offers[0].Id) && !world.Buy(b.Id, "weapon-shop", offers[0].Id), "One vendor purchase winner");
        var trainer = world.Services(0, 0).Single(s => s.Service == "class-trainer"); a.Position = trainer.Position;
        a.Data.State.Points["smash"] = new() { Ability = "smash", Points = 3 }; var banked = a.Data.State.Banked;
        Check.Require(world.Respec(a.Id) && a.Data.State.Points.Count == 0 && a.Data.State.Banked == banked + 3, "Trainer refunds investments");
    }
}
