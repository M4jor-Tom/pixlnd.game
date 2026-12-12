using System.Text.Json;
using Pixlnd.Domain.Generated;

namespace Pixlnd.Domain.Simulation;

public sealed partial class Expedition
{
    private ExpeditionCheckpoint? retainedCheckpoint;

    /// <summary>A detached generated graph for the host's atomic store. Delivered ground pickups retire on reload.</summary>
    public ExpeditionCheckpoint CaptureCheckpoint()
    {
        var world = new WorldState
        {
            WorldId = Id,
            Seed = Generator.Seed,
            Clock = Day * design.Time.DayS + Clock,
            Elapsed = Elapsed,
            Lands = lands.Values.ToDictionary(l => $"{l.X},{l.Z}", l => new SavedLandEntry { Land = $"{l.X},{l.Z}", Value = Rules.Copy(l.Data) }),
            Vendors = [],
            Sites = [],
            Mobs = [],
            Characters = heroes.Values.ToDictionary(h => h.Id, h => new CharacterWorldPosition { Character = h.Id, Position = h.Position.ToList(), Respawn = h.Respawn.ToList() })
        };
        foreach (var site in sites.Values)
        {
            var saved = new SavedSite
            {
                Id = site.Id,
                Family = site.Layout.Family,
                Volumes = Rules.Copy(site.Layout.Volumes),
                Pending = site.PendingRefresh,
                Cleared = site.Cleared,
                Completed = site.Completed,
                Cycle = site.Cycle,
                Mobs = [],
                Rewards = [],
                SpiritLevels = [],
                RoomLevels = Rules.Element(site.Layout.Family == SavedSiteFamily.Ruins ? new[] { site.RoomLevel, site.RoomLevel, site.RoomLevel } : Array.Empty<int>()),
                Contents = Rules.Copy(contents[site.Id])
            };
            foreach (var enemy in enemies.Values.Where(e => e.SiteId == site.Id))
            {
                saved.Mobs.Add(enemy.Id, CaptureMob(enemy, site.Cycle, !(site.Layout.Family == SavedSiteFamily.Supplier && site.Completed)));
                if (enemy.Data.Spirit.Length > 0) saved.SpiritLevels.Add(enemy.Data.Key, new() { Assignment = enemy.Data.Key, Level = site.InitialBossLevels[enemy.Data.Key] });
            }
            foreach (var receipt in issued.Where(r => r.Contains(site.Id + "/", StringComparison.Ordinal)))
            {
                var reward = new SavedReward { Source = receipt, Delivered = true, Level = Math.Max(1, site.BossLevel), Payload = [] };
                if (receipt.StartsWith("kill/", StringComparison.Ordinal)) reward.Position = new(Rules.Element(new[] { site.Layout.Centre[0], site.Layout.Floor, site.Layout.Centre[1] }));
                if (receipt.StartsWith("mission/", StringComparison.Ordinal)) { reward.Classes = new(Rules.Element(site.RewardClass is null ? Array.Empty<string>() : new[] { site.RewardClass })); reward.ClassId = new(Rules.Element(site.RewardClass ?? "")); }
                saved.Rewards.Add(receipt, reward);
            }
            // An unfreed rescue retains its death-time class without marking its package issued.
            if (site.Layout.Family == SavedSiteFamily.Supplier && site.Cleared && !site.Completed && site.RewardClass is not null)
            {
                var source = $"mission/{site.Id}/{site.Cycle}";
                saved.Rewards.Add(source, new SavedReward { Source = source, Delivered = false, Level = Math.Max(1, site.BossLevel), Payload = [], Classes = new(Rules.Element(new[] { site.RewardClass })), ClassId = new(Rules.Element(site.RewardClass)) });
            }
            world.Sites.Add(site.Id, saved);
        }
        foreach (var enemy in enemies.Values.Where(e => e.SiteId == "")) world.Mobs.Add(enemy.Id, CaptureMob(enemy, enemy.Cycle, true));
        foreach (var (id, offers) in stock)
            world.Vendors.Add(id, new() { Vendor = id, Value = new() { Day = Day, Level = stockContext[id].Level, Ceiling = stockContext[id].Ceiling, Items = offers.Select(o => Rules.Copy(o.Item)).ToList() } });
        var personal = retainedCheckpoint?.PersonalWorlds.ToDictionary(p => p.Character) ?? [];
        var graph = new ExpeditionCheckpoint
        {
            Version = 1,
            CheckpointId = Guid.NewGuid().ToString("N"),
            World = world,
            Residents = heroes.Values.Select(h => Rules.Copy(h.Data)).ToList(),
            PersonalWorlds = heroes.Values.Select(h =>
            {
                var value = personal.TryGetValue(h.Id, out var existing) ? Rules.Copy(existing) : new ExpeditionPersonalWorld { Character = h.Id, World = Id, Location = world.Characters[h.Id], DiscoveredLands = [], DiscoveredPortals = [], DiscoveredShrines = [], DiscoveredFlightPoints = [], Lore = [], Claims = [] };
                value.Location = world.Characters[h.Id]; return value;
            }).ToList(),
            Exploration = retainedCheckpoint is null ? [] : Rules.Copy(retainedCheckpoint.Exploration),
            PermanentSources = retainedCheckpoint is null ? [] : Rules.Copy(retainedCheckpoint.PermanentSources),
            Improvements = (retainedCheckpoint?.Improvements.Where(i => i.Kind != ExpeditionImprovementKind.SupplierRescue).Select(Rules.Copy) ?? []).Concat(sites.Values.Where(s => s.Layout.Family == SavedSiteFamily.Supplier && s.Completed).Select(s => new ExpeditionWorldImprovement { Source = s.Id, Kind = ExpeditionImprovementKind.SupplierRescue })).ToList(),
            Realms = retainedCheckpoint is null ? [] : Rules.Copy(retainedCheckpoint.Realms),
            TravelPoints = retainedCheckpoint is null ? [] : Rules.Copy(retainedCheckpoint.TravelPoints)
        };
        var errors = catalog.ValidateBound("expedition-checkpoint", graph);
        if (errors.Count > 0) throw new DomainAdmissionException(errors);
        return graph;
    }

    private SavedMobEntry CaptureMob(Enemy enemy, long cycle, bool eligible)
    {
        var combat = new SavedCombat
        {
            Threat = enemy.Threats.ToDictionary(e => e.Key, e => new SavedThreat { Player = e.Key, Amount = Rules.Element(e.Value.Value) }),
            Order = enemy.Threats.ToDictionary(e => e.Key, e => new SavedOrder { Player = e.Key, Order = e.Value.Order }),
            Provoked = enemy.Provoked.ToDictionary(id => id, id => new SavedProvocation { Player = id, Provoked = true }),
            NextOrder = enemy.NextOrder,
            Current = enemy.Target ?? "",
            Taunt = enemy.Taunter ?? "",
            TauntLeft = Math.Max(0, enemy.TauntUntil - Elapsed),
            Returning = enemy.Returning
        };
        var mob = new SavedMob
        {
            Species = enemy.Species,
            Hostility = enemy.Hostility,
            Role = enemy.Data.Role,
            Level = enemy.Level,
            Seed = enemy.Data.Seed,
            Cycle = cycle,
            Hp = enemy.Hp,
            MaxHp = Rules.Element(enemy.MaxHp),
            Damage = enemy.Damage,
            PowerBase = enemy.PowerBase,
            Pack = enemy.Data.Pack,
            Home = [.. enemy.Data.Home],
            Position = enemy.Position.ToList(),
            Dead = !enemy.Alive,
            Eligible = eligible,
            Combat = combat
        };
        if (enemy.Data.Boss)
        {
            var wasActive = enemy.Warning is "stomp" or "charge" || enemy.Charging;
            mob.Special = new(Rules.Element(new SavedSpecial
            {
                Phase = SpecialPhase.Cooldown,
                Left = wasActive ? (double)design.InitialEncounters.SpecialProfile.CooldownS : Math.Max(0, enemy.SpecialAt - Elapsed),
                Recovery = wasActive ? design.InitialEncounters.SpecialProfile.RecoveryS : Math.Max(0, enemy.RecoveryUntil - Elapsed),
                Engaged = enemy.Target is not null,
                Target = "",
                Origin = Rules.Element(Array.Empty<double>()),
                Endpoint = Rules.Element(Array.Empty<double>())
            }));
        }
        return new SavedMobEntry { Mob = enemy.Id, Value = mob };
    }

    /// <summary>Admission creates a new authority; failure cannot mutate an existing live world.</summary>
    public static Expedition FromCheckpoint(Catalog catalog, ExpeditionCheckpoint checkpoint)
    {
        var errors = catalog.ValidateBound("expedition-checkpoint", checkpoint);
        if (errors.Count > 0) throw new DomainAdmissionException(errors);
        var graph = Rules.Copy(checkpoint); var saved = graph.World;
        var sim = new Expedition(catalog, checked((long)saved.Seed)) { Id = saved.WorldId, Elapsed = saved.Elapsed, retainedCheckpoint = graph };
        sim.Day = (long)Math.Floor(saved.Clock / sim.design.Time.DayS); sim.Clock = saved.Clock % sim.design.Time.DayS;
        foreach (var entry in saved.Lands)
        {
            var coords = entry.Key.Split(',');
            if (coords.Length != 2 || !int.TryParse(coords[0], out var x) || !int.TryParse(coords[1], out var z)) throw new DomainAdmissionException(["world.lands: malformed land key"]);
            var land = sim.EnsureLand(x, z);
            if (!DomainJson.Equivalent(JsonSerializer.SerializeToNode(land.Data, Rules.Json), JsonSerializer.SerializeToNode(entry.Value.Value, Rules.Json))) throw new DomainAdmissionException([$"world.lands[{entry.Key}]: current generated geography mismatch"]);
        }
        if (!sim.sites.Keys.ToHashSet().SetEquals(saved.Sites.Keys)) throw new DomainAdmissionException(["world.sites: partial required site set"]);
        foreach (var portable in graph.Residents)
        {
            var position = saved.Characters[portable.State.Id];
            if (portable.State.Level > int.MaxValue || !sim.Generator.InBounds(Position.From(position.Position)) || !sim.Generator.InBounds(Position.From(position.Respawn))) throw new DomainAdmissionException(["residents: invalid runtime level or finite-world location"]);
            var hero = new Hero(portable, Position.From(position.Position)) { Respawn = Position.From(position.Respawn), Connected = false, Mp = (double)sim.design.Resources.Mp.Max, Stamina = (double)sim.design.Movement.Stamina.Max, BlockPower = sim.design.Defence.Block.Max.GetDouble() };
            sim.items.Recalculate(hero); hero.Hp = hero.MaxHp; sim.heroes.Add(hero.Id, hero);
        }
        foreach (var (id, value) in saved.Sites) sim.RestoreSite(sim.sites[id], value);
        sim.RestoreAmbient(saved.Mobs);
        foreach (var (id, vendor) in saved.Vendors)
        {
            sim.stock[id] = vendor.Value.Items.Select((item, index) => new ShopOffer($"{id}/{sim.Day}/restored-{index}", item, sim.Price(item))).ToList();
            sim.stockContext[id] = ((int)vendor.Value.Level, (int)vendor.Value.Ceiling);
        }
        return sim;
    }

    private void RestoreSite(Site site, SavedSite saved)
    {
        if (!DomainJson.Equivalent(JsonSerializer.SerializeToNode(site.Layout.Volumes, Rules.Json), JsonSerializer.SerializeToNode(saved.Volumes, Rules.Json)) || saved.Family != site.Layout.Family) throw new DomainAdmissionException([$"sites[{site.Id}]: geometry/family mismatch"]);
        if (!site.Layout.Assignments.Select(a => site.Id + "/" + a.Key).ToHashSet().SetEquals(saved.Mobs.Keys)) throw new DomainAdmissionException([$"sites[{site.Id}]: partial population"]);
        site.Cycle = (int)saved.Cycle; site.Cleared = saved.Cleared; site.Completed = saved.Completed; site.PendingRefresh = saved.Pending; site.Populated = true;
        if (site.Layout.Family == SavedSiteFamily.Ruins) site.RoomLevel = saved.RoomLevels[0].GetInt32();
        var expectedContents = contents[site.Id];
        if (!expectedContents.Rubble.Keys.ToHashSet().SetEquals(saved.Contents.Rubble.Keys) || !expectedContents.Props.Keys.ToHashSet().SetEquals(saved.Contents.Props.Keys) || expectedContents.Traps.Count != saved.Contents.Traps.Count || saved.Contents.Props.Any(p => p.Value.Value.Hp > expectedContents.Props[p.Key].Value.Hp) || saved.Contents.Traps.Any(t => t.Hit.Any(id => !heroes.ContainsKey(id)))) throw new DomainAdmissionException([$"sites[{site.Id}]: current contents mismatch"]);
        contents[site.Id] = saved.Contents;
        foreach (var assignment in site.Layout.Assignments)
        {
            var id = site.Id + "/" + assignment.Key; var value = saved.Mobs[id].Value;
            if (value.Level > int.MaxValue || value.Role != assignment.Role || value.Seed != assignment.Seed || value.Pack != assignment.Pack || !value.Home.SequenceEqual(assignment.Home) || value.Hp > value.MaxHp.GetDouble() || value.Dead != (value.Hp == 0) || !Generator.InBounds(Position.From(value.Position))) throw new DomainAdmissionException([$"sites[{site.Id}].mobs[{id}]: incarnation mismatch"]);
            var power = (double)(design.InitialEncounters.PowerBaseOffset + assignment.Tier);
            var expectedHp = Rules.Curve((int)value.Level) * 200 * Math.Pow(2, power * 0.25) * (assignment.Boss ? (double)design.InitialEncounters.BossHpMult : 1);
            var expectedDamage = Rules.Curve((int)value.Level) * design.Combat.EnemyAttack.Mult * Math.Pow(2, power * 0.25) * (assignment.Boss ? design.InitialEncounters.BossDamageMult : 1);
            if (value.MaxHp.GetDouble() != expectedHp || value.Damage != expectedDamage || value.PowerBase != power) throw new DomainAdmissionException([$"sites[{site.Id}].mobs[{id}]: current stat curve mismatch"]);
            var enemy = new Enemy(id, site.Id, assignment, (int)value.Level, value.MaxHp.GetDouble(), value.Damage) { Hp = value.Hp, Position = Position.From(value.Position), Target = value.Combat.Current.Length == 0 ? null : value.Combat.Current, Taunter = value.Combat.Taunt.Length == 0 ? null : value.Combat.Taunt, TauntUntil = Elapsed + value.Combat.TauntLeft, Returning = value.Combat.Returning, NextOrder = (long)value.Combat.NextOrder, Land = site.Land, PowerBase = power };
            foreach (var (hero, threat) in value.Combat.Threat)
            {
                if (!value.Combat.Order.TryGetValue(hero, out var order)) throw new DomainAdmissionException([$"mobs[{id}]: threat without engagement order"]);
                enemy.Threats.Add(hero, new Threat(threat.Amount.GetDouble(), (long)order.Order));
            }
            enemy.Provoked.UnionWith(value.Combat.Provoked.Where(p => p.Value.Provoked).Select(p => p.Key));
            if (value.Special.Value is { } special)
            {
                var state = catalog.ReadBound<SavedSpecial>("saved-special", special.GetRawText());
                enemy.SpecialAt = Elapsed + state.Left; enemy.RecoveryUntil = Elapsed + state.Recovery;
            }
            enemies.Add(id, enemy);
            if (assignment.Boss) { site.BossLevel = enemy.Level; if (assignment.Spirit.Length > 0) site.InitialBossLevels.Add(assignment.Key, (int)saved.SpiritLevels[assignment.Key].Level); }
        }
        if (site.Cleared != !enemies.Values.Any(e => e.SiteId == site.Id && e.Alive)) throw new DomainAdmissionException([$"sites[{site.Id}]: invalid clear predicate"]);
        foreach (var reward in saved.Rewards.Values)
        {
            // ponytail: only emitted metadata-only pending rewards restore; rolled pending items need a delivery queue.
            if (!reward.Delivered && (site.Layout.Family != SavedSiteFamily.Supplier || !site.Cleared || site.Completed || reward.Source != $"mission/{site.Id}/{site.Cycle}" || reward.Payload.Count != 0))
                throw new DomainAdmissionException([$"sites[{site.Id}].rewards: unsupported undelivered payload; original must be retained"]);
            if (reward.Delivered) issued.Add(reward.Source);
            if (reward.ClassId.Value is { ValueKind: JsonValueKind.String } cls && cls.GetString() is { Length: > 0 } classId)
            {
                if (!items.Classes.ContainsKey(classId) || reward.Classes.Value is not { ValueKind: JsonValueKind.Array } choices || !choices.EnumerateArray().Any(c => c.GetString() == classId))
                    throw new DomainAdmissionException([$"sites[{site.Id}].rewards.class_id: selected class must belong to the saved class snapshot"]);
                site.RewardClass = classId;
            }
        }
    }
}
