using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using Pixlnd.Domain;
using Pixlnd.Domain.Generated;
using Pixlnd.Domain.Simulation;
using Pixlnd.Domain.Storage;

internal static class StoreChecks
{
    private static readonly JsonSerializerOptions Json = DomainJson.CreateOptions();
    internal static void Run(Catalog catalog, string root, string output)
    {
        Check.Require(Path.IsPathFullyQualified(output) && Directory.Exists(output), "Explicit existing isolated output required");
        var directory = Path.Combine(output, "checkpoint-store");
        Check.Require(!Directory.Exists(directory), "Use a fresh store check output");
        Directory.CreateDirectory(directory);
        var saveRoot = Path.Combine(directory, "world");
        var world = Fixture(catalog);
        // Persistence-only arranged records: not claims that these sources/pets are generated or earnable yet.
        var enriched = world.CaptureCheckpoint();
        enriched.World.Clock = 86400 - 1;
        enriched.Exploration.Add(Rules.Element(new { x = 1, y = -2 }));
        enriched.Realms.Add(new() { Id = "realm-here", Lands = ["0,0"] });
        enriched.TravelPoints.Add(new() { Id = "portal-here", Land = "0,0", Kind = ExpeditionTravelKind.Portal, Position = world.Heroes["store-a"].Position.ToList() });
        enriched.PermanentSources.Add(new() { Key = "book-here", Kind = PersonalPermanentSourceKind.OneTimeBook, Land = "0,0", Reward = "iron-cube" });
        var personal = enriched.PersonalWorlds.Single(p => p.Character == "store-a");
        personal.DiscoveredLands.Add("0,0"); personal.DiscoveredPortals.Add("portal-here");
        personal.Lore.Add(new() { Realm = "realm-here", Progress = 10 });
        personal.Claims.Add(new() { Character = "store-a", World = world.Id, SourceKind = PersonalPermanentSourceKind.OneTimeBook, SourceKey = "book-here" });
        enriched.Improvements.Add(new() { Source = world.Sites.Values.First(s => s.Layout.Family == SavedSiteFamily.Ruins).Id, Kind = ExpeditionImprovementKind.RemovedBarrier });
        world = Expedition.FromCheckpoint(catalog, enriched);
        using (var store = CheckpointStore.Open(catalog, saveRoot))
        {
            Check.Require(store.Load() is null, "Missing initial checkpoint is explicit");
            store.Save(world.CaptureCheckpoint());
            var original = File.ReadAllBytes(store.CheckpointPath);
            Child(root, directory, "locked", saveRoot);
            var snapshot = world.CaptureCheckpoint();
            snapshot.World.Lands["0,0"].Value.Village.Height++;
            Reject(() => store.Save(snapshot), "Invalid geography cannot replace checkpoint");
            Check.Require(File.ReadAllBytes(store.CheckpointPath).SequenceEqual(original) && !File.Exists(store.PreviousPath), "Invalid candidate preserved original bytes before any backup/temp write");
            snapshot = world.CaptureCheckpoint();
            var pending = snapshot.World.Sites.Values.SelectMany(s => s.Rewards.Values).First(r => !r.Delivered);
            pending.ClassId = new(Rules.Element("unknown-class"));
            Reject(() => store.Save(snapshot), "Unknown pending mission class rejects before publication");
            snapshot = world.CaptureCheckpoint();
            pending = snapshot.World.Sites.Values.SelectMany(s => s.Rewards.Values).First(r => !r.Delivered);
            pending.Payload.Add(ItemRules.Item("consumable", "life-potion", "", 1));
            Reject(() => store.Save(snapshot), "Unsupported undelivered payload fails closed, never silently retires");
            Check.Require(File.ReadAllBytes(store.CheckpointPath).SequenceEqual(original) && !File.Exists(store.PreviousPath), "Malformed/unsupported pending reward originals retained");
            foreach (var point in Enum.GetValues<CheckpointWritePoint>())
            {
                store.BeforeWritePoint = p => { if (p == point) throw new IOException("injected " + p); };
                Reject(() => store.Save(world.CaptureCheckpoint()), "Injected write failure must surface");
                Check.Require(File.ReadAllBytes(store.CheckpointPath).SequenceEqual(original), "Fault before replace preserves original");
                store.BeforeWritePoint = null;
            }
            var h = world.Heroes["store-a"];
            h.Data.State.Coins += 7;
            store.Save(world.CaptureCheckpoint());
            Check.Require(File.ReadAllBytes(store.PreviousPath).SequenceEqual(original), "Retained previous-good checkpoint is exact");
            var exported = Path.Combine(directory, "hero.json");
            store.ExportHero(h.Id, exported);
            h.Data.State.Coins += 999; // Export must reflect committed, not live, authority.
            Reject(() => store.ExportHero(h.Id, exported), "Export refuses to overwrite an existing original");
            File.Copy(store.CheckpointPath, Path.Combine(directory, "expected.json"));
        }
        File.WriteAllText(Path.Combine(directory, "before-cold.txt"), DateTimeOffset.UtcNow.ToString("O"));
        Child(root, directory, "cold", saveRoot);
        foreach (var point in Enum.GetValues<CheckpointWritePoint>())
        {
            Child(root, directory, "crash-" + point, saveRoot);
            Check.Require(File.ReadAllBytes(Path.Combine(saveRoot, "checkpoint.json")).SequenceEqual(File.ReadAllBytes(Path.Combine(directory, "expected.json"))), "Abrupt exit before publication preserves exact original bytes");
            Child(root, directory, "cold", saveRoot);
        }
        Portable(catalog, directory);
        Originals(catalog, directory, saveRoot);
        Console.WriteLine("Store: cold process, lock, crash lock release, durable previous-good, write faults, exact ownership/threat/stock, original protection and portable transfer passed.");
    }

    private static Expedition Fixture(Catalog catalog)
    {
        var world = new Expedition(catalog, 26879);
        var a = world.CreateHero("store-a", "human", "warrior", "Alice");
        var b = world.CreateHero("store-b", "elf", "mage", "Bob");
        a.Data.State.Coins = BigInteger.Parse("9007199254740993");
        a.Data.KnownRecipes.Add("iron-cube"); a.Data.KeyItems.Add("reins");
        a.Data.Appearance.HairRgb = new([1, 2, 3]);
        a.Data.ArtifactOriginRealms.Add(new() { Id = "realm-elsewhere", World = "previous-world" });
        a.Data.Artifacts.Add(new() { Id = "artifact-a", OriginRealm = "realm-elsewhere", TraversalKind = ArtifactTraversalKind.ClimbSpeed, RaisesStat = ["attack-power", "hp", "climb-speed"] });
        a.Data.Pets.Add(new() { Id = "pet-a", Creature = "collie", Name = "Dog", Level = 3, Xp = 123, Hydration = 50, BossOrigin = false, Cage = new() { Id = "cage-a", Pet = "pet-a" } });
        a.Data.ActivePet = new("pet-a");
        b.Data.State.Coins = 2147483648;
        var ruins = world.Sites.Values.First(s => s.Layout.Family == SavedSiteFamily.Ruins);
        var enemy = world.Enemies.Values.First(e => e.SiteId == ruins.Id);
        a.Position = enemy.Position - new Position(0, 0, 2.5); world.Face(a.Id, 0, 1);
        Check.Require(world.Attack(a.Id), "Real hit for saved survivor HP/threat");
        enemy.Provoked.Add(a.Id);
        var vendor = world.Services(0, 0).Single(s => s.Service == "weapon-shop");
        a.Position = vendor.Position;
        var offers = world.Shop(a.Id, "weapon-shop");
        Check.Require(world.Buy(a.Id, "weapon-shop", offers[0].Id), "Real purchase for saved stock/inventory");
        // Current-rule legal worn gear is not weakened by low-level import.
        a.Data.State.Equipment["main-hand"].Item.Level = 100;
        a.Data.State.Equipment["main-hand"].Item.Modifier = uint.MaxValue;
        a.Data.State.Equipment["main-hand"].Item.MinusModifier = uint.MaxValue;
        var camp = world.Sites.Values.First(s => s.Layout.Family == SavedSiteFamily.Camp);
        foreach (var member in world.Enemies.Values.Where(e => e.SiteId == camp.Id).ToArray())
        {
            member.StunUntil = 100000; a.Position = member.Position - new Position(0, 0, 2.5); world.Face(a.Id, 0, 1);
            for (var hit = 0; member.Alive && hit < 50; hit++) { a.AttackAt = 0; Check.Require(world.Attack(a.Id), "Real camp reward kill"); }
            Check.Require(!member.Alive, "Camp member defeated");
        }
        var reward = world.Drops.Values.First(d => d.Receipt.StartsWith("mission/" + camp.Id + "/", StringComparison.Ordinal) && d.Item is not null);
        a.Position = reward.Position;
        Check.Require(world.Pickup(a.Id, reward.Id) && !world.Pickup(b.Id, reward.Id), "Single reward recipient is committed alongside shared receipt");
        var rescues = world.Sites.Values.Where(s => s.Layout.Family == SavedSiteFamily.Supplier).Take(2).ToArray();
        foreach (var rescue in rescues)
        {
            foreach (var member in world.Enemies.Values.Where(e => e.SiteId == rescue.Id)) member.Hp = 0;
            rescue.Cleared = true; rescue.RewardClass = a.Data.State.ClassId;
        }
        a.Position = Position.From(rescues[1].Layout.Captive.Value!.Value.EnumerateArray().Select(v => v.GetDouble()).ToList());
        Check.Require(world.FreeCaptive(a.Id, rescues[1].Id), "Explicit freeing completes second arranged cleared rescue");
        a.Position = new(ruins.Layout.Centre[0], ruins.Layout.Floor, ruins.Layout.Centre[1]);
        b.Position = new(camp.Layout.Centre[0], camp.Layout.Floor, camp.Layout.Centre[1]);
        Check.Require(ruins.Contains(a.Position) && camp.Contains(b.Position), "Distinct saved occupied sites");
        return world;
    }

    internal static void ChildRun(Catalog catalog, string mode, string saveRoot, string directory)
    {
        if (mode == "locked")
        {
            Reject(() => { using var other = CheckpointStore.Open(catalog, saveRoot); }, "Second process must reject held root lock");
            return;
        }
        if (mode.StartsWith("crash-", StringComparison.Ordinal))
        {
            var point = Enum.Parse<CheckpointWritePoint>(mode[6..]);
            using var store = CheckpointStore.Open(catalog, saveRoot);
            store.BeforeWritePoint = p => { if (p == point) Environment.Exit(73); };
            store.Save(store.Load()!.CaptureCheckpoint());
            throw new InvalidOperationException("Crash fault was not reached");
        }
        using var reader = CheckpointStore.Open(catalog, saveRoot);
        var restored = reader.Load()!;
        var actual = restored.CaptureCheckpoint();
        Check.Require(restored.Drops.Count == 0 && restored.RewardReceipts.Any(r => r.StartsWith("mission/", StringComparison.Ordinal)), "Delivered loose rewards retire, issuance and recipient remain");
        var expected = DomainJson.ParseObject(File.ReadAllText(Path.Combine(directory, "expected.json")));
        var encoded = JsonSerializer.SerializeToNode(actual, Json)!.AsObject();
        expected.Remove("checkpoint-id"); encoded.Remove("checkpoint-id");
        Check.Require(DomainJson.Equivalent(expected, encoded), "Cold restore preserves complete generated graph except new capture ID");
        Check.Require(restored.Heroes.Count == 2 && restored.Heroes.Values.All(h => !h.Connected && h.Hp == h.MaxHp), "Cold residents disconnected/refilled");
        var rescue = restored.Sites.Values.First(s => s.Layout.Family == SavedSiteFamily.Supplier);
        Check.Require(rescue.Cleared && !rescue.Completed && restored.SupplierCeiling(0, 0) == 1, "Cold clear is not rescue completion; separately freed rescue persists");
        var ruins = restored.Sites.Values.Single(s => s.Layout.Family == SavedSiteFamily.Ruins);
        var survivor = restored.Enemies.Values.First(e => e.SiteId == ruins.Id);
        var hp = survivor.Hp;
        restored.SetConnected("store-a", true); restored.SetConnected("store-b", true); restored.Advance(0.1);
        Check.Require(!rescue.Completed && !restored.RewardReceipts.Any(r => r.StartsWith("mission/" + rescue.Id + "/", StringComparison.Ordinal)), "Cold unoccupied clear issues no rescue reward");
        var camp = restored.Sites.Values.First(s => s.Layout.Family == SavedSiteFamily.Camp);
        Check.Require(camp.PendingRefresh && camp.Cycle == 0 && restored.Enemies.Values.Where(e => e.SiteId == camp.Id).All(e => !e.Alive) && restored.Drops.Count == 0, "Cold occupied midnight defers camp and never reissues collected package");
        Check.Require(ruins.PendingRefresh && survivor.Hp == hp, "Other occupied site retains survivor HP at midnight");
        var freed = restored.Sites.Values.First(s => s.Layout.Family == SavedSiteFamily.Supplier && s.Completed);
        Check.Require(restored.Enemies.Values.Where(e => e.SiteId == freed.Id).All(e => !e.Alive), "Cold completed rescue never renews");
        foreach (var hero in restored.Heroes.Values) hero.Position = hero.Respawn;
        restored.Advance(0.1);
        Check.Require(!camp.PendingRefresh && camp.Cycle == 1 && restored.Enemies.Values.Where(e => e.SiteId == camp.Id).All(e => e.Alive) && survivor.Hp == hp, "Last exit renews only eligible dead members, preserving survivors");
    }

    private static void Portable(Catalog catalog, string directory)
    {
        var importedPath = Path.Combine(directory, "hero.json");
        var bytes = File.ReadAllBytes(importedPath);
        var world = new Expedition(catalog, 26879); world.CreateHero("host", "dwarf", "rogue", "Host");
        using var target = CheckpointStore.Open(catalog, Path.Combine(directory, "other-world"));
        target.Save(world.CaptureCheckpoint());
        var imported = target.ImportHero(importedPath);
        Check.Require(imported.Id == world.Id && imported.Id == target.Load()!.Id, "Import retains target saved-world identity");
        var hero = imported.Heroes["store-a"];
        Check.Require(JsonSerializer.Serialize(hero.Portable, Json) == File.ReadAllText(importedPath), "Exact committed portable hero survives transfer, including high-power worn gear/seeds");
        var village = imported.Lands[(0, 0)].Plan.Village;
        Check.Require(hero.Position == new Position(village.Centre[0], village.Height, village.Centre[1]) && hero.Respawn == hero.Position && !hero.Connected, "First entry uses target starting position, disconnected");
        var freshPersonal = imported.CaptureCheckpoint().PersonalWorlds.Single(p => p.Character == hero.Id);
        Check.Require(imported.SupplierCeiling(0, 0) == 0 && freshPersonal.Claims.Count == 0 && freshPersonal.Lore.Count == 0 && freshPersonal.DiscoveredPortals.Count == 0, "No foreign shared progress/personal claims/travel/lore transferred");
        var before = File.ReadAllBytes(target.CheckpointPath);
        Reject(() => target.ImportHero(importedPath), "Duplicate resident cannot replace persisted hero");
        foreach (var payload in new[] { "{", "{\"version\":99}", File.ReadAllText(importedPath).Replace("\"name\":\"Alice\"", "\"name\":\"Alice\",\"hp\":1", StringComparison.Ordinal) })
        {
            var bad = Path.Combine(directory, "invalid-import.json"); File.WriteAllText(bad, payload);
            Reject(() => target.ImportHero(bad), "Malformed/unknown portable import");
            Check.Require(File.ReadAllText(bad) == payload && File.ReadAllBytes(target.CheckpointPath).SequenceEqual(before), "Invalid import and last-good checkpoint unchanged");
        }
        Check.Require(File.ReadAllBytes(importedPath).SequenceEqual(bytes), "Portable original unchanged");
    }

    private static void Originals(Catalog catalog, string directory, string root)
    {
        using (var store = CheckpointStore.Open(catalog, root))
        {
            var lastGood = File.ReadAllBytes(store.CheckpointPath);
            var goodGraph = store.Load()!.CaptureCheckpoint();
            foreach (var payload in new[] { "{", System.Text.Encoding.UTF8.GetString(lastGood).Replace("\"version\":1", "\"version\":99", StringComparison.Ordinal), System.Text.Encoding.UTF8.GetString(lastGood).Replace("\"version\":1", "\"unexpected\":1,\"version\":1", StringComparison.Ordinal) })
            {
                File.WriteAllText(store.CheckpointPath, payload);
                Reject(() => store.Load(), "Invalid current checkpoint fails closed");
                Reject(() => store.Save(goodGraph), "Invalid original may not be replaced");
                Check.Require(File.ReadAllText(store.CheckpointPath) == payload, "Unknown/malformed original preserved exactly");
            }
            File.WriteAllBytes(store.CheckpointPath, lastGood);
            var previous = File.ReadAllBytes(store.PreviousPath);
            File.WriteAllText(store.PreviousPath, "unknown previous");
            Reject(() => store.Save(goodGraph), "Unknown previous-good file must not be overwritten");
            Check.Require(File.ReadAllText(store.PreviousPath) == "unknown previous" && File.ReadAllBytes(store.CheckpointPath).SequenceEqual(lastGood), "Malformed previous and current originals preserved");
            File.WriteAllBytes(store.PreviousPath, previous);
            var other = new Expedition(catalog, 26879); other.CreateHero("different", "human", "warrior", "Other");
            Reject(() => store.Save(other.CaptureCheckpoint()), "Same seed never authorizes replacing another world");
            Check.Require(File.ReadAllBytes(store.CheckpointPath).SequenceEqual(lastGood), "Foreign world rejected without replacement");
        }
        var unowned = Path.Combine(directory, "unowned"); Directory.CreateDirectory(unowned);
        File.WriteAllText(Path.Combine(unowned, "unknown.json"), "unknown");
        Reject(() => { using var invalid = CheckpointStore.Open(catalog, unowned); }, "Never adopt nonempty unmarked save root");
        Check.Require(Directory.GetFiles(unowned).Length == 1, "Unmarked root untouched");
        var checkpointPath = Path.Combine(root, "checkpoint.json");
        var valid = File.ReadAllBytes(checkpointPath);
        File.WriteAllText(checkpointPath, "unknown original");
        Reject(() => { using var invalid = CheckpointStore.Open(catalog, root); }, "Invalid original rejects Open, not just Load");
        Check.Require(File.ReadAllText(checkpointPath) == "unknown original", "Failed Open preserves original");
        File.WriteAllBytes(checkpointPath, valid);
        var unknownRoot = Path.Combine(directory, "unknown-format");
        using (var empty = CheckpointStore.Open(catalog, unknownRoot)) { }
        var marker = Path.Combine(unknownRoot, ".pixlnd-csharp-store");
        File.WriteAllText(marker, "pixlnd-csharp/checkpoint-store/v99\n");
        Reject(() => { using var invalid = CheckpointStore.Open(catalog, unknownRoot); }, "Unknown store format rejects without migration");
        Check.Require(File.ReadAllText(marker).EndsWith("v99\n", StringComparison.Ordinal), "Unknown marker preserved");
        Reject(() => { using var relative = CheckpointStore.Open(catalog, "relative"); }, "Relative save root rejected");
        var large = Path.Combine(directory, "oversize.json");
        using (var file = File.Create(large)) file.SetLength(AtomicFile.MaximumBytes + 1L);
        using (var store = CheckpointStore.Open(catalog, root))
        {
            Reject(() => store.ImportHero(large), "Oversize import rejects before allocation/admission");
            Check.Require(File.ReadAllBytes(store.CheckpointPath).SequenceEqual(valid), "Oversize original/checkpoint unchanged");
        }
        if (OperatingSystem.IsLinux())
        {
            var link = Path.Combine(directory, "linked-root"); Directory.CreateSymbolicLink(link, root);
            Reject(() => { using var invalid = CheckpointStore.Open(catalog, link); }, "Symlink save roots cannot redirect into another store");
        }
    }

    private static void Child(string root, string directory, string mode, string saveRoot)
    {
        var info = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in new[] { typeof(StoreChecks).Assembly.Location, "store-child", root, mode, saveRoot, directory }) info.ArgumentList.Add(arg);
        var label = Path.Combine(directory, mode + "-" + Guid.NewGuid().ToString("N"));
        File.WriteAllText(label + ".command.json", JsonSerializer.Serialize(info.ArgumentList.Prepend(info.FileName)));
        using var child = Process.Start(info)!;
        var stdout = child.StandardOutput.ReadToEndAsync(); var stderr = child.StandardError.ReadToEndAsync();
        if (!child.WaitForExit(45000)) { child.Kill(entireProcessTree: true); child.WaitForExit(); throw new TimeoutException("Owned store child timed out"); }
        Task.WaitAll(stdout, stderr);
        File.WriteAllText(label + ".stdout", stdout.Result);
        File.WriteAllText(label + ".stderr", stderr.Result);
        File.WriteAllText(label + ".exit", child.ExitCode.ToString());
        Check.Require(child.ExitCode == (mode.StartsWith("crash-", StringComparison.Ordinal) ? 73 : 0), $"Store child {mode} failed: {stderr.Result}");
    }

    private static void Reject(Action action, string message)
    {
        try { action(); }
        catch (Exception e) when (e is IOException or DomainAdmissionException or JsonException or ArgumentException) { return; }
        throw new InvalidOperationException(message);
    }
}
