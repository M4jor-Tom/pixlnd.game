using Pixlnd.Domain;
using Pixlnd.Domain.Simulation;

internal static class ConsumableChecks
{
    internal static void Run(Catalog catalog)
    {
        var world = new Expedition(catalog, 26879); var h = world.CreateHero("consumable", "human", "warrior", "Hero");
        h.Hp = 10;
        Check.Require(world.UseConsumable(h.Id, 0) && h.Data.State.Bag[0].Count == 4, "Potion consumes once at acceptance");
        world.Move(h.Id, new(1, 0)); world.Advance(0.5);
        Check.Require(Math.Abs(h.Hp - 60) < 1e-8, "Moving potion heals configured fraction");
        world.CancelConsumable(h.Id); world.Advance(0.5); Check.Require(h.Hp == 60, "Cancellation retains prior healing without refund");
        h.Data.State.Bag.Add(ItemRules.Item("consumable", "ginseng-soup", "", 1));
        world.Move(h.Id, new(0, 0)); Check.Require(world.UseConsumable(h.Id, 1), "Healing food accepted while still");
        world.Move(h.Id, new(1, 0)); world.Advance(0.1); Check.Require(h.Hp == 60 && h.Consumable is null, "Food cancels on movement");
        Check.Require(world.UseConsumable(h.Id, 0), "Another potion"); world.SetConnected(h.Id, false);
        Check.Require(h.Consumable is null && h.Data.State.Bag[0].Count == 3, "Disconnect cancels transient channel without refund");
        world.SetConnected(h.Id, true);
        var gear = ItemRules.Item("weapon", "sword", "iron", 1); gear.Modifier = uint.MaxValue - 1; gear.MinusModifier = uint.MaxValue;
        h.Data.State.Bag.Add(gear); Check.Require(world.Equip(h.Id, h.Data.State.Bag.Count - 1, "main-hand"), "Persistable rolled gear");
        var rules = new ItemRules(catalog); var crit = rules.RolledStat(h, "crit"); var haste = rules.RolledStat(h, "haste"); var regen = rules.RolledStat(h, "regeneration");
        var seed = h.Portable.State.Equipment["main-hand"].Item;
        var restored = Expedition.FromCheckpoint(catalog, world.CaptureCheckpoint()); var cold = restored.Heroes[h.Id];
        var item = cold.Portable.State.Equipment["main-hand"].Item;
        Check.Require(item.Modifier == seed.Modifier && item.MinusModifier == seed.MinusModifier && rules.RolledStat(cold, "crit") == crit && rules.RolledStat(cold, "haste") == haste && rules.RolledStat(cold, "regeneration") == regen, "Exact stored seeds reproduce rolled results after reload");
        Check.Require(cold.Consumable is null, "No offline channel continuation");
        Console.WriteLine("Consumables/rolled stats: moving potion, partial heal/cancel, immobile food, disconnect semantics and exact seed/stat cold roundtrip passed.");
    }
}
