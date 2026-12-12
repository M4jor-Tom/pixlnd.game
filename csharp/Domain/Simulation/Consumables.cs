using Pixlnd.Domain.Generated;

namespace Pixlnd.Domain.Simulation;

internal sealed class ConsumableChannel(double duration, double healing, bool sitting)
{
    internal double Left = duration;
    internal readonly double PerSecond = healing / duration;
    internal readonly bool Sitting = sitting;
}

public sealed partial class Expedition
{
    public bool UseConsumable(string id, int bagIndex)
    {
        if (!CanAct(id, out var h) || bagIndex < 0 || bagIndex >= h.Data.State.Bag.Count) return false;
        var item = h.Data.State.Bag[bagIndex];
        if (item.Type != "consumable") return false;
        var row = catalog.Get<ConsumablesSource>("consumables").Entries.Single(e => e.Key == item.Subtype).Value;
        if (!row.HealMult.IsPresent || row.Use.Value is not ("channel" or "sit")) return false;
        var sitting = row.Use.Value == "sit";
        var input = movement.GetValueOrDefault(id);
        if (sitting && (input.X != 0 || input.Z != 0 || input.Jump || input.SwimVertical != 0)) return false;
        item.Count--; if (item.Count == 0) h.Data.State.Bag.RemoveAt(bagIndex);
        h.Consumable = new(sitting ? design.Consumables.FoodChannelS.GetDouble() : design.Consumables.PotionChannelS.GetDouble(), Rules.Curve((double)item.Level, (int)item.Rarity) * (double)row.HealMult.Value!.Value, sitting);
        return true;
    }
    public bool CancelConsumable(string id)
    {
        if (!heroes.TryGetValue(id, out var h)) return false;
        h.Consumable = null; return true;
    }
    private void TickConsumable(Hero h, double dt)
    {
        if (h.Consumable is not { } channel) return;
        var input = movement.GetValueOrDefault(h.Id);
        if (channel.Sitting && (input.X != 0 || input.Z != 0 || input.Jump || input.SwimVertical != 0)) { h.Consumable = null; return; }
        var active = Math.Min(dt, channel.Left); channel.Left -= active;
        h.Hp = Math.Min(h.MaxHp, h.Hp + active * channel.PerSecond);
        if (channel.Left <= 0) h.Consumable = null;
    }
}
