using System.Text.Json;
using Pixlnd.Domain.Generated;

namespace Pixlnd.Domain.Simulation;

public sealed class Site
{
    public string Id { get; }
    public Land Land { get; }
    internal SavedSiteLayout Layout { get; }
    public SavedSiteLayout Geometry => Rules.Copy(Layout);
    public bool Cleared { get; internal set; }
    public bool Completed { get; internal set; }
    public bool PendingRefresh { get; internal set; }
    public int Cycle { get; internal set; }
    internal bool Populated;
    internal int BossLevel, RoomLevel;
    internal Dictionary<string, int> InitialBossLevels { get; } = [];
    internal string? RewardClass;
    internal Site(string id, Land land, SavedSiteLayout layout) => (Id, Land, Layout) = (id, land, layout);
    /// <summary>Volumes are [minimum X,Y,Z,width,height,depth] in logical world coordinates.</summary>
    public bool Contains(Position p) => Layout.Volumes.Any(v => p.X >= v[0] && p.X <= v[0] + v[3] && p.Y >= v[1] && p.Y <= v[1] + v[4] && p.Z >= v[2] && p.Z <= v[2] + v[5]);
}

public sealed class GroundReward
{
    public string Id { get; }
    public string Receipt { get; }
    public Position Position { get; }
    public double ExpiresAt { get; }
    public long Coins { get; }
    internal SavedItem? Data { get; }
    public SavedItem? Item => Data is null ? null : Rules.Copy(Data);
    internal GroundReward(string id, string receipt, Position position, double expires, long coins, SavedItem? item) => (Id, Receipt, Position, ExpiresAt, Coins, Data) = (id, receipt, position, expires, coins, item);
}

public sealed partial class Expedition
{
    private readonly HashSet<string> issued = [];
    public IReadOnlyCollection<string> RewardReceipts => issued.ToArray();
    public int SupplierCeiling(int x, int z) => Math.Min(4, sites.Values.Count(s => s.Land.X == x && s.Land.Z == z && s.Layout.Family == SavedSiteFamily.Supplier && s.Completed));

    private void Defeated(Enemy enemy, Hero finisher)
    {
        enemy.Warning = null; enemy.Charging = false; enemy.Threats.Clear();
        items.GainKillXp(finisher, enemy.Level);
        sites.TryGetValue(enemy.SiteId, out var site); var receipt = $"kill/{enemy.Id}/{(site is null ? enemy.Cycle : site.Cycle)}";
        if (issued.Add(receipt))
        {
            var loot = design.Loot;
            if (random.NextDouble() < loot.Coins.Chance) Drop(receipt, enemy.Position, null, (long)(loot.Coins.Base + loot.Coins.PerLevel * enemy.Level));
            if (random.NextDouble() < loot.GearChance) Drop(receipt, enemy.Position, Gear(enemy.Level, RollRarity(), null, true));
            if (random.NextDouble() < loot.ConsumableChance) Drop(receipt, enemy.Position, ItemRules.Item("consumable", loot.ConsumablePool[random.Next(loot.ConsumablePool.Count)], "", Rules.ItemPower(enemy.Level, random.Next(-(int)loot.LevelSpread, (int)loot.LevelSpread + 1))));
            if (creatureRows[enemy.Species].Drops.Value is { ValueKind: JsonValueKind.Array } speciesDrops)
            {
                var ingredients = catalog.Get<IngredientsSource>("ingredients").Entries.Select(i => i.Key).ToHashSet();
                foreach (var source in speciesDrops.EnumerateArray().Select(v => v.GetString()!))
                    if (ingredients.Contains(source) && random.NextDouble() < loot.SpeciesDropChance) Drop(receipt, enemy.Position, ItemRules.Item("ingredient", source, "", Rules.Power(enemy.Level)));
            }
            if (enemy.Data.Boss && site is not null)
            {
                Drop(receipt, enemy.Position, Gear(enemy.Level, Math.Min(4, (int)enemy.Data.Tier + (int)loot.BossRarityShift), null, false));
                if (enemy.Data.Spirit.Length > 0) Drop(receipt, enemy.Position, ItemRules.Item("material", enemy.Data.Spirit, enemy.Data.Spirit, Rules.Power(site.InitialBossLevels[enemy.Data.Key])));
                site.BossLevel = enemy.Level;
            }
        }
        if (site is not null && !enemies.Values.Any(e => e.SiteId == site.Id && e.Alive))
        {
            site.Cleared = true;
            var classes = heroes.Values.Where(h => h.Connected && site.Contains(h.Position)).Select(h => h.Data.State.ClassId).Distinct().ToArray();
            site.RewardClass = classes.Length > 0 ? classes[random.Next(classes.Length)] : finisher.Data.State.ClassId;
            if (site.Layout.Family == SavedSiteFamily.Camp) Complete(site);
        }
    }
    private void Drop(string receipt, Position at, SavedItem? item, long coins = 0)
    {
        var id = $"{receipt}/{drops.Count}/{Guid.NewGuid():N}";
        var scatter = design.Loot.Ground.Scatter;
        var p = at + new Position((random.NextDouble() * 2 - 1) * scatter, 0, (random.NextDouble() * 2 - 1) * scatter);
        drops.Add(id, new GroundReward(id, receipt, p, Elapsed + (double)design.Loot.Ground.LifetimeS, coins, item));
    }
    public bool Pickup(string id, string dropId)
    {
        if (!Available(id, out var h) || !drops.TryGetValue(dropId, out var drop) || (drop.Position - h.Position).Length > design.Loot.Ground.PickupRadius || drop.ExpiresAt <= Elapsed) return false;
        var candidate = Rules.Copy(h.Data.State);
        if (drop.Data is not null) items.AddItem(candidate, drop.Data);
        candidate.Coins += drop.Coins;
        if (!items.Commit(h, candidate)) return false;
        drops.Remove(dropId); return true;
    }
    public bool FreeCaptive(string id, string siteId)
    {
        if (!Available(id, out var h) || !sites.TryGetValue(siteId, out var s) || s.Layout.Family != SavedSiteFamily.Supplier || !s.Cleared || s.Completed) return false;
        var captive = s.Layout.Captive.Value!.Value.EnumerateArray().Select(v => v.GetDouble()).ToArray();
        if ((h.Position - Position.From(captive)).Length > settlement.Npc.InteractRadius) return false;
        Complete(s); return true;
    }
    private void Complete(Site site)
    {
        if (site.Completed) return;
        site.Completed = true;
        if (site.Layout.Family == SavedSiteFamily.Ruins) return;
        var receipt = $"mission/{site.Id}/{site.Cycle}";
        if (!issued.Add(receipt)) return;
        var p = design.InitialEncounters.MissionPackage;
        var tier = site.Layout.Tier.Value!.Value.GetInt32();
        var at = new Position(site.Layout.Centre[0], site.Layout.Floor + p.DeliveryHeight, site.Layout.Centre[1]);
        Drop(receipt, at, null, (long)p.CoinPerGrade * (tier + 1));
        Drop(receipt, at, Gear(Math.Max(1, site.BossLevel), Math.Min(4, tier + (int)p.RarityShift), site.RewardClass, false));
        Drop(receipt, at, ItemRules.Item("consumable", p.Potion, "", Rules.Power(Math.Max(1, site.BossLevel)), (int)p.PotionRarity, (int)p.PotionCount));
        var gems = new[] { p.Gems.First, p.Gems.Second, p.Gems.Third, p.Gems.Fourth };
        Drop(receipt, at, ItemRules.Item("ingredient", gems[tier], "", Rules.Power(Math.Max(1, site.BossLevel)), count: (int)p.GemCountPerGrade * (tier + 1)));
    }
    private void Midnight()
    {
        foreach (var site in sites.Values.Where(s => !(s.Layout.Family == SavedSiteFamily.Supplier && s.Completed))) site.PendingRefresh = true;
        stock.Clear(); stockContext.Clear();
    }
    private void TickSites()
    {
        foreach (var site in sites.Values)
        {
            var occupied = heroes.Values.Any(h => h.Connected && site.Contains(h.Position));
            if (!site.PendingRefresh || occupied || !heroes.Values.Any(h => h.Connected)) continue;
            site.PendingRefresh = false;
            if (site.Layout.Family == SavedSiteFamily.Supplier && site.Completed) continue;
            site.Cycle++; site.Completed = false; site.Cleared = false;
            foreach (var a in site.Layout.Assignments)
            {
                var id = site.Id + "/" + a.Key;
                if (!enemies.TryGetValue(id, out var enemy) || !enemy.Alive) enemies[id] = Spawn(id, site, a);
            }
            RenewContents(site);
        }
    }
    private int RollRarity()
    {
        var weights = design.Loot.RarityWeights.Entries.OrderBy(e => e.Key).Select(e => e.Value).ToArray();
        var roll = random.NextDouble() * weights.Sum();
        for (var i = 0; i < weights.Length; i++) { roll -= weights[i]; if (roll < 0) return i; }
        return weights.Length - 1;
    }
    private SavedItem Gear(int level, int rarity, string? classId, bool spread)
    {
        classId ??= items.Classes.Keys.ElementAt(random.Next(items.Classes.Count));
        var cls = items.Classes[classId];
        var kinds = design.Loot.GearKinds.Entries.ToArray();
        var roll = random.NextDouble() * kinds.Sum(k => k.Value); var kind = kinds[^1].Key;
        foreach (var k in kinds) { roll -= k.Value; if (roll < 0) { kind = k.Key; break; } }
        var power = Rules.ItemPower(level, spread ? random.Next(-(int)design.Loot.LevelSpread, (int)design.Loot.LevelSpread + 1) : 0);
        SavedItem item;
        if (kind == "weapon")
        {
            var weapon = cls.WeaponTypes[random.Next(cls.WeaponTypes.Count)];
            item = ItemRules.Item("weapon", weapon, Rules.MaterialFor(items.Weapons[weapon]), power, rarity);
        }
        else
        {
            var type = kind switch { "chest" => "chest-armor", "shoulders" => "shoulder-armor", _ => kind };
            item = ItemRules.Item(type, "", cls.ArmorMaterial, power, rarity);
        }
        item.Modifier = random.NextInt64(0, (long)uint.MaxValue + 1); item.MinusModifier = random.NextInt64(0, (long)uint.MaxValue + 1);
        return item;
    }
}
