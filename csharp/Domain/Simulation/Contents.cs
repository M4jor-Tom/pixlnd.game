using Pixlnd.Domain.Generated;

namespace Pixlnd.Domain.Simulation;

public sealed record ContentObject(string Id, string Kind, Position Position, double Width, double Depth);

public sealed partial class Expedition
{
    public IReadOnlyList<ContentObject> ContentObjects => content.Values.ToArray();
    private readonly Dictionary<string, ContentObject> content = [];
    private readonly Dictionary<string, SavedContents> contents = [];

    public SavedContents SiteContents(string site) => Rules.Copy(contents[site]);
    public TrapPhase GetTrapPhase(string site, int index) => contents[site].Traps[index].Phase;
    public bool ContentVisible(string site, string id)
    {
        var obj = content[id]; var state = contents[site];
        return obj.Kind == "rubble" ? !state.Rubble[id].Value.Broken : obj.Kind == "spikes" || state.Props[id].Value.Hp > 0;
    }
    private void BuildContents(Site site)
    {
        var c = new SavedContents { Rubble = [], Props = [], Traps = [] }; contents.Add(site.Id, c);
        var e = design.InitialEncounters;
        foreach (var boss in site.Layout.Assignments.Where(a => a.Boss))
        {
            var home = Position.From(boss.Home); var edge = (double)e.Rubble.VoxelSize;
            var arena = site.Layout.Components.First(v => home.X >= v[0] && home.X <= v[0] + v[2] && home.Z >= v[1] && home.Z <= v[1] + v[3]);
            for (var i = 0; i < (int)e.Rubble.PerArena; i++)
            {
                var angle = Math.Tau * (i + 0.5) / (int)e.Rubble.PerArena;
                var pos = new Position(arena[0] + arena[2] / 2 + Math.Cos(angle) * arena[2] / 3, site.Layout.Floor, arena[1] + arena[3] / 2 + Math.Sin(angle) * arena[3] / 3);
                var id = $"{site.Id}/rubble/{boss.Key}/{i}";
                content.Add(id, new(id, "rubble", pos, edge, edge));
                c.Rubble.Add(id, new() { Rubble = id, Value = new() { Broken = false, RestoreAt = 0 } });
            }
        }
        if (site.Layout.Family != SavedSiteFamily.Ruins) return;
        var room = 0; var trap = 0;
        foreach (var component in site.Layout.Components)
        {
            var centre = new Position(component[0] + component[2] / 2, site.Layout.Floor, component[1] + component[3] / 2);
            if (component[2] == (double)e.Ruins.Room.First && component[3] == (double)e.Ruins.Room.Second)
            {
                void Prop(string kind, int ordinal, Position position, double hp)
                {
                    var id = $"{site.Id}/{kind}/{room}/{ordinal}";
                    content.Add(id, new(id, kind, position, (double)e.Rubble.VoxelSize, (double)e.Rubble.VoxelSize));
                    c.Props.Add(id, new() { Prop = id, Value = new() { Hp = hp } });
                }
                for (var i = 0; i < (int)e.Furnishings.Vase.PerRoom; i++) Prop("vase", i, centre + new Position((i == 0 ? -1 : 1) * component[2] / 3, 0, component[3] / 3), (double)e.Furnishings.Vase.Hp);
                for (var i = 0; i < (int)e.Furnishings.Table.PerRoom; i++)
                {
                    var pos = centre + new Position(-component[2] / 3, 0, -component[3] / 3); Prop("table", i, pos, (double)e.Furnishings.Table.Hp);
                }
                room++;
            }
            else if (component[2] == (double)e.Ruins.Corridor.First && component[3] == (double)e.Ruins.Corridor.Second && trap < (int)e.Spikes.Count)
            {
                var pos = centre + new Position(component[2] / 2 - (double)e.Spikes.Footprint.First / 2, 0, 0);
                var id = $"{site.Id}/spikes/{trap}";
                content.Add(id, new(id, "spikes", pos, (double)e.Spikes.Footprint.First, (double)e.Spikes.Footprint.Second));
                c.Traps.Add(new() { Phase = TrapPhase.Idle, Left = 0, Hit = [] }); trap++;
            }
        }
    }
    private void IssueTables(Site site)
    {
        if (site.Layout.Family != SavedSiteFamily.Ruins) return;
        foreach (var table in content.Values.Where(o => o.Kind == "table" && o.Id.StartsWith(site.Id + "/", StringComparison.Ordinal)))
        {
            var receipt = $"furnishing/{table.Id}/{site.Cycle}";
            if (!issued.Add(receipt)) continue;
            var t = design.InitialEncounters.Furnishings.Table;
            Drop(receipt, table.Position, ItemRules.Item("ingredient", t.Flask, "", 1, count: (int)t.FlaskCount));
            var level = enemies.Values.First(e => e.SiteId == site.Id && !e.Data.Boss).Level;
            Drop(receipt, table.Position, ItemRules.Item("consumable", t.Potion, "", Rules.ItemPower(level, random.Next(-(int)design.Loot.LevelSpread, (int)design.Loot.LevelSpread + 1)), (int)t.PotionRarity, (int)t.PotionCount));
        }
    }
    private void DamageContents(Position centre, double radius, double damage, string receiptSource, bool shatter = false)
    {
        foreach (var site in sites.Values)
        {
            var c = contents[site.Id];
            foreach (var obj in content.Values.Where(o => (o.Position - centre).Length <= radius && o.Id.StartsWith(site.Id + "/", StringComparison.Ordinal)))
            {
                if (obj.Kind == "rubble" && shatter && c.Rubble.TryGetValue(obj.Id, out var rubble) && !rubble.Value.Broken)
                {
                    rubble.Value.Broken = true;
                    rubble.Value.RestoreAt = Day * design.Time.DayS + Clock + (double)design.InitialEncounters.Rubble.RestoreWorldHours * design.Time.DayS / 24;
                }
                if (!c.Props.TryGetValue(obj.Id, out var prop) || prop.Value.Hp <= 0) continue;
                prop.Value.Hp = Math.Max(0, prop.Value.Hp - Rules.Mitigate(damage, (double)design.InitialEncounters.Furnishings.Armor, 0, false, design.Combat.ArmorFloor));
                if (prop.Value.Hp == 0 && obj.Kind == "vase")
                {
                    var receipt = $"furnishing/{obj.Id}/{site.Cycle}";
                    if (!issued.Add(receipt)) continue;
                    var level = enemies.Values.First(e => e.SiteId == site.Id && !e.Data.Boss).Level; var v = design.InitialEncounters.Furnishings.Vase;
                    Drop(receipt, obj.Position, null, (long)(v.CoinBase + v.CoinPerLevel * level));
                }
            }
        }
    }
    private void TickContents(double dt)
    {
        foreach (var site in sites.Values)
        {
            var occupied = heroes.Values.Any(h => h.Connected && site.Contains(h.Position)); var c = contents[site.Id];
            foreach (var rubble in c.Rubble.Values.Where(r => r.Value.Broken && r.Value.RestoreAt <= Day * design.Time.DayS + Clock))
                if (!occupied && !heroes.Values.Any(h => h.Connected && (h.Position - content[rubble.Rubble].Position).Length <= (double)design.InitialEncounters.Rubble.VoxelSize)) { rubble.Value.Broken = false; rubble.Value.RestoreAt = 0; }
            var traps = content.Values.Where(o => o.Kind == "spikes" && o.Id.StartsWith(site.Id + "/", StringComparison.Ordinal)).ToArray();
            for (var i = 0; i < traps.Length; i++)
            {
                var obj = traps[i]; var state = c.Traps[i]; var p = design.InitialEncounters.Spikes;
                var victims = heroes.Values.Where(h => h.Connected && h.Alive && Math.Abs(h.Position.X - obj.Position.X) <= obj.Width / 2 && Math.Abs(h.Position.Z - obj.Position.Z) <= obj.Depth / 2 && h.Position.Y - obj.Position.Y >= (double)p.VictimHeight.First && h.Position.Y - obj.Position.Y <= (double)p.VictimHeight.Second).ToArray();
                if (state.Phase == TrapPhase.Idle && victims.Length > 0) { state.Phase = TrapPhase.Warning; state.Left = p.WarningS; }
                else
                {
                    state.Left = Math.Max(0, state.Left - dt);
                    if (state.Left == 0 && state.Phase == TrapPhase.Warning) { state.Phase = TrapPhase.Active; state.Left = p.ActiveS; }
                    else if (state.Left == 0 && state.Phase == TrapPhase.Active) { state.Phase = TrapPhase.Cooldown; state.Left = (double)p.CooldownS; }
                    else if (state.Left == 0 && state.Phase == TrapPhase.Cooldown) { state.Phase = TrapPhase.Idle; state.Hit.Clear(); }
                }
                if (state.Phase == TrapPhase.Active)
                    foreach (var h in victims.Where(h => !state.Hit.Contains(h.Id))) { Hurt(h, (double)p.Damage, false, null, trap: true); state.Hit.Add(h.Id); }
            }
        }
    }
    private void RenewContents(Site site)
    {
        var c = contents[site.Id];
        foreach (var prop in c.Props.Values) prop.Value.Hp = prop.Prop.Contains("/vase/", StringComparison.Ordinal) ? (double)design.InitialEncounters.Furnishings.Vase.Hp : (double)design.InitialEncounters.Furnishings.Table.Hp;
        foreach (var trap in c.Traps) { trap.Phase = TrapPhase.Idle; trap.Left = 0; trap.Hit.Clear(); }
        IssueTables(site);
    }
}
