using Pixlnd.Domain.Generated;

namespace Pixlnd.Domain.Simulation;

public sealed record ServiceNpc(string Id, string Service, Position Position);
public sealed record ShopOffer(string Id, SavedItem Item, long Price);
public sealed record SleepProposal(string Id, string Initiator, string[] Members, string[] Accepted);

public sealed partial class Expedition
{
    private readonly Dictionary<string, List<ShopOffer>> stock = [];
    private readonly Dictionary<string, (int Level, int Ceiling)> stockContext = [];
    private SleepProposal? sleep;
    public SleepProposal? PendingSleep => sleep is null ? null : new(sleep.Id, sleep.Initiator, [.. sleep.Members], [.. sleep.Accepted]);
    public IReadOnlyList<ServiceNpc> Services(int x, int z)
    {
        var village = EnsureLand(x, z).Data.Village; var s = settlement;
        var buildings = s.Buildings.ToArray();
        var roles = s.Npc.Roles; var radius = s.RingRadius;
        var result = new List<ServiceNpc>();
        for (var i = 0; i < buildings.Length; i++)
        {
            if (!roles.Entries.Any(e => e.Key == buildings[i])) continue;
            var angle = i * Math.Tau / buildings.Length;
            result.Add(new($"{x},{z}/{buildings[i]}", buildings[i], new(village.Centre[0] + Math.Sin(angle) * radius, village.Height, village.Centre[1] + Math.Cos(angle) * radius)));
        }
        return result;
    }
    private bool NearService(Hero h, string service, out ServiceNpc npc)
    {
        var land = Generator.LandAt(h.Position);
        npc = Services(land.X, land.Z).First(n => n.Service == service);
        return (npc.Position - h.Position).Length <= settlement.Npc.InteractRadius;
    }
    public bool Recover(string id)
    {
        if (!Available(id, out var h) || !NearService(h, "inn", out var inn)) return false;
        h.Hp = h.MaxHp; h.Respawn = inn.Position; return true;
    }
    public bool Respec(string id)
    {
        if (!Available(id, out var h) || !NearService(h, "class-trainer", out _)) return false;
        var fee = settlement.Trainer.RespecFeePerLevel * h.Data.State.Level;
        if (h.Data.State.Coins < fee) return false;
        h.Data.State.Coins -= fee; h.Data.State.Banked += h.Data.State.Points.Values.Sum(v => (int)v.Points); h.Data.State.Points.Clear(); return true;
    }
    public IReadOnlyList<ShopOffer> Shop(string id, string service)
    {
        if (service is not ("weapon-shop" or "armor-shop" or "item-shop") || !Available(id, out var h) || !NearService(h, service, out var npc)) return [];
        if (!stock.TryGetValue(npc.Id, out var offers))
        {
            offers = []; var land = Generator.LandAt(h.Position); var ceiling = SupplierCeiling(land.X, land.Z);
            var sourceLevel = (int)Math.Round(Math.Max(1, (int)h.Data.State.Level - (int)design.EnemyLevel.Below) + (Math.Max(1, (int)h.Data.State.Level + (int)design.EnemyLevel.Above) - Math.Max(1, (int)h.Data.State.Level - (int)design.EnemyLevel.Below)) * lands[land].Danger, MidpointRounding.AwayFromZero);
            stockContext[npc.Id] = (sourceLevel, ceiling);
            var count = (int)settlement.Shop.Stock;
            if (service == "item-shop")
                foreach (var consumable in design.Loot.ConsumablePool)
                {
                    var item = ItemRules.Item("consumable", consumable, "", Rules.Power((int)h.Data.State.Level));
                    offers.Add(new($"{npc.Id}/{consumable}", item, Price(item)));
                }
            else for (var i = 0; i < count; i++)
                {
                    SavedItem item;
                    do { item = Gear(sourceLevel, Math.Min(ceiling, RollRarity()), null, true); }
                    while ((item.Type == "weapon") != (service == "weapon-shop"));
                    offers.Add(new($"{npc.Id}/{Day}/{i}", item, Price(item)));
                }
            stock.Add(npc.Id, offers);
        }
        return offers.Select(o => new ShopOffer(o.Id, Rules.Copy(o.Item), o.Price)).ToArray();
    }
    public bool Buy(string id, string service, string offerId)
    {
        if (!Available(id, out var h)) return false;
        var offer = Shop(id, service).FirstOrDefault(o => o.Id == offerId);
        if (offer is null || h.Data.State.Coins < offer.Price) return false;
        var candidate = Rules.Copy(h.Data.State); candidate.Coins -= offer.Price; items.AddItem(candidate, offer.Item);
        if (!items.Commit(h, candidate)) return false;
        if (service != "item-shop") foreach (var offers in stock.Values) offers.RemoveAll(o => o.Id == offerId);
        return true;
    }
    public bool Sell(string id, string service, int bagIndex)
    {
        if (!Available(id, out var h) || service is not ("weapon-shop" or "armor-shop" or "item-shop") || !NearService(h, service, out _) || bagIndex < 0 || bagIndex >= h.Data.State.Bag.Count) return false;
        var item = h.Data.State.Bag[bagIndex];
        var candidate = Rules.Copy(h.Data.State);
        candidate.Coins += (long)(Price(item) * design.Prices.Sell) * item.Count;
        candidate.Bag.RemoveAt(bagIndex); return items.Commit(h, candidate);
    }
    public long Price(SavedItem item)
    {
        var key = item.Type == "weapon" ? "weapon" : item.Type is "chest-armor" or "boots" or "gloves" or "shoulder-armor" ? "armor" : item.Type is "ring" or "amulet" ? "ring|amulet" : item.Type == "consumable" ? "consumable" : "material";
        var bases = design.Prices.Base; var rarity = design.Prices.RarityMult.Entries.Single(e => (int)e.Key == (int)item.Rarity).Value;
        return (long)(bases.Entries.Single(e => e.Key == key).Value * (double)item.Level * rarity);
    }
    private bool SleepHours()
    {
        var config = settlement.Inn.Sleep;
        var hours = config.Hours; var hour = Clock / design.Time.DayS * 24;
        return hour >= (double)hours[0] || hour <= (double)hours[1];
    }
    public string? ProposeSleep(string id)
    {
        if (sleep is not null || !Available(id, out var h) || !NearService(h, "inn", out _) || !SleepHours()) return null;
        sleep = new(Guid.NewGuid().ToString("N"), id, heroes.Values.Where(p => p.Connected).Select(p => p.Id).Order().ToArray(), []);
        return sleep.Id;
    }
    public bool ConsentSleep(string id, string proposal, bool accept)
    {
        if (sleep is null || sleep.Id != proposal || !sleep.Members.Contains(id) || !heroes[id].Connected) return false;
        if (!accept) { CancelSleep(); return true; }
        sleep = sleep with { Accepted = sleep.Accepted.Append(id).Distinct().ToArray() };
        if (sleep.Accepted.Length != sleep.Members.Length) return true;
        var initiator = heroes[sleep.Initiator]; var config = settlement.Inn.Sleep; var fee = (long)config.Fee;
        if (!SleepHours() || initiator.Data.State.Coins < fee) { CancelSleep(); return false; }
        initiator.Data.State.Coins -= fee;
        var next = (double)config.TargetHour / 24 * design.Time.DayS;
        if (Clock > next) { Day++; Midnight(); }
        Clock = next; CancelSleep(); TickSites(); return true;
    }
    public void CancelSleep() => sleep = null;
}
