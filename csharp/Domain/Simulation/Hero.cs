using Pixlnd.Domain.Generated;

namespace Pixlnd.Domain.Simulation;

public sealed class Hero
{
    internal PortableCharacterSave Data { get; set; }
    public PortableCharacterSave Portable => Rules.Copy(Data);
    public string Id => Data.State.Id;
    public Position Position { get; internal set; }
    public Position Respawn { get; internal set; }
    public Position Facing { get; internal set; } = new(0, 0, 1);
    public Position AimDirection { get; internal set; } = new(0, 0, 1);
    public Position Velocity { get; internal set; }
    public bool Connected { get; internal set; } = true;
    public double Hp { get; internal set; }
    public double MaxHp { get; internal set; }
    public double Mp { get; internal set; }
    public double Stamina { get; internal set; }
    public double BlockPower { get; internal set; }
    public double Stealth { get; internal set; }
    public bool Blocking { get; internal set; }
    public bool Climbing { get; internal set; }
    public bool Grounded { get; internal set; } = true;
    public bool Alive => Hp > 0;
    public double DodgeUntil { get; internal set; }
    public double StunUntil { get; internal set; }
    internal double RespawnAt, AttackAt, LastDrainAt, ComboAt, Absorb, FallFrom;
    internal bool NoFallDamage;
    internal bool NextCrit;
    internal ConsumableChannel? Consumable;
    internal double SlowUntil, SlowMult = 1;
    internal int Combo;
    internal Dictionary<string, double> Cooldowns { get; } = [];
    internal List<ActiveAbility> Active { get; } = [];
    internal List<Dot> Dots { get; } = [];
    internal Hero(PortableCharacterSave data, Position position) => (Data, Position, Respawn) = (data, position, position);
    public int Points(string ability) => Data.State.Points.TryGetValue(ability, out var value) ? (int)value.Points : 0;
    public double Cooldown(string ability, double now) => Cooldowns.TryGetValue(ability, out var end) ? Math.Max(0, end - now) : 0;
}

internal sealed class ActiveAbility(string id, AbilityRuntime runtime, double start, double end, Position origin, Position facing, double effect)
{
    internal string Id = id;
    internal AbilityRuntime Runtime = runtime;
    internal double Start = start, End = end, Effect = effect, HealDelivered;
    internal Position Origin = origin, Facing = facing;
    internal Dictionary<string, int> Contacts = [];
    internal double BaseDamage;
}

internal sealed class Dot(string source, string kind, double damage, double next, double end, double interval)
{
    internal string Source = source, Kind = kind;
    internal double Damage = damage, Next = next, End = end, Interval = interval;
}

public sealed class ItemRules
{
    private readonly Catalog catalog;
    private readonly GeneratorDesign design;
    internal readonly Dictionary<string, ClassSourceRow> Classes;
    internal readonly Dictionary<string, WeaponSourceRow> Weapons;
    private readonly Dictionary<string, MaterialSourceRow> materials;
    private readonly Dictionary<string, EquipmentSlotSourceRow> slots;
    internal readonly Dictionary<string, AbilitySourceRow> Abilities;
    internal readonly Dictionary<string, AbilityRuntime> Runtimes;
    internal ItemRules(Catalog catalog)
    {
        this.catalog = catalog; design = catalog.Generators.Design;
        Classes = catalog.Get<ClassesSource>("classes").Entries.ToDictionary(e => e.Key, e => e.Value);
        Weapons = catalog.Get<WeaponTypesSource>("weapon-types").Entries.ToDictionary(e => e.Key, e => e.Value);
        materials = catalog.Get<MaterialsSource>("materials").Entries.ToDictionary(e => e.Key, e => e.Value);
        slots = catalog.Get<EquipmentSlotsSource>("equipment-slots").Slots.ToDictionary(e => e.Id);
        Abilities = catalog.Get<AbilitiesSource>("abilities").Entries.ToDictionary(e => e.Key, e => e.Value);
        Runtimes = design.Abilities.Entries.ToDictionary(e => e.Key, e => e.Value);
    }

    public static SavedItem Item(string type, string subtype, string material, int power, int rarity = 0, int count = 1) => new()
    { Type = type, Subtype = subtype, Material = material, Level = power, Rarity = rarity, UpgradeCount = 0, Modifier = 0, MinusModifier = 0, Count = count };

    internal Hero Create(string id, string race, string classId, string name, Position position, Gender gender, Appearance? appearance)
    {
        if (!Classes.TryGetValue(classId, out var cls)) throw new ArgumentException("Unknown class");
        if (name.Length is < 2 or > 16 || name.Any(c => c < 32 || c > 126)) throw new ArgumentException("Name requires 2–16 printable ASCII characters");
        var weapon = cls.WeaponTypes[0]; var starter = design.Combat.StarterWeapon;
        var state = new CharacterState { Id = id, ClassId = classId, Spec = cls.Specializations[0], Level = 1, Xp = 0, Banked = 0, Coins = design.StartingInventory.Coins, Points = [], Bag = [], Equipment = [] };
        state.Equipment.Add("main-hand", new SavedEquipmentEntry { Slot = "main-hand", Item = Item("weapon", weapon, Rules.MaterialFor(Weapons[weapon]), (int)starter.Level, (int)starter.Rarity) });
        foreach (var entry in design.StartingInventory.Consumables.Entries) state.Bag.Add(Item("consumable", entry.Key, "", 1, count: (int)entry.Value));
        var portable = new PortableCharacterSave { State = state, Race = race, Name = name, Gender = gender, Appearance = appearance ?? new Appearance { Id = "appearance-" + id }, KnownRecipes = [], KeyItems = [], ArtifactOriginRealms = [], Artifacts = [], Platinum = 0, Pets = [] };
        var errors = catalog.ValidateBound("portable-character-save", portable);
        if (errors.Count != 0) throw new DomainAdmissionException(errors);
        var hero = new Hero(portable, position) { Mp = (double)design.Resources.Mp.Max, Stamina = (double)design.Movement.Stamina.Max, BlockPower = design.Defence.Block.Max.GetDouble() };
        Recalculate(hero); hero.Hp = hero.MaxHp; return hero;
    }

    public double GearHp(SavedItem item, string slot)
    {
        if (!slots.TryGetValue(slot, out var entry) || !entry.HpMult.IsPresent || item.Type is not ("weapon" or "chest-armor" or "gloves" or "boots" or "shoulder-armor")) return 0;
        return Rules.Curve((double)item.Level + design.GearHp.UpgradeStep * (double)item.UpgradeCount, (int)item.Rarity) * design.GearHp.CurveMult * entry.HpMult.Value!.Value * (design.GearHp.Base + (materials.TryGetValue(item.Material, out var mat) ? mat.HpBonus.Value ?? 0 : 0));
    }
    public static double Roll(SavedItem item) => (double)(((item.MinusModifier << 16) + item.Modifier) % 21) / 20;
    internal double RolledStat(Hero h, string stat)
    {
        double result = 0;
        foreach (var (slot, entry) in h.Data.State.Equipment)
        {
            var item = entry.Item;
            if (!materials.TryGetValue(item.Material, out var material)) continue;
            var big = slot == "chest" || item.Type == "weapon" && Weapons[item.Subtype].Hands.Value == SourceHands.Number2h;
            var curve = Rules.Curve((double)item.Level + design.GearHp.UpgradeStep * (double)item.UpgradeCount, (int)item.Rarity);
            var r = Roll(item);
            result += stat switch
            {
                "crit" => curve / 8 * (big ? 0.1 : 0.05) * (1 - r + (material.CritBonus.Value ?? 0)),
                "haste" => curve / 8 * (big ? 0.2 : 0.1) * (r + (material.TempoBonus.Value ?? 0)),
                "regeneration" => curve * (slot == "chest" ? 0.2 : 0.1) * (8 * r + (material.RegenBonus.Value ?? 0)),
                _ => throw new ArgumentException("Unknown rolled stat")
            };
        }
        return result;
    }
    internal void Recalculate(Hero hero)
    {
        var cls = Classes[hero.Data.State.ClassId];
        var guardian = hero.Data.State.Spec == "guardian" ? 1.25 : 1;
        hero.MaxHp = Rules.Curve((int)hero.Data.State.Level) * 2 * 100 * cls.HpMultiplierAlpha * guardian + hero.Data.State.Equipment.Sum(e => GearHp(e.Value.Item, e.Key));
        hero.Hp = Math.Min(hero.Hp, hero.MaxHp);
    }
    internal double Armor(Hero hero, bool resistance)
    {
        double sum = 0;
        foreach (var (slot, entry) in hero.Data.State.Equipment)
        {
            if (!materials.TryGetValue(entry.Item.Material, out var mat)) continue;
            var mult = resistance ? mat.ResiMult.Value ?? 0 : mat.ArmorMult.Value ?? 0;
            var slotMult = slot == "chest" ? 1 : 0.5;
            sum += Rules.Curve((double)entry.Item.Level + design.GearHp.UpgradeStep * (double)entry.Item.UpgradeCount, (int)entry.Item.Rarity) * slotMult * mult;
        }
        return sum;
    }
    internal double Damage(Hero hero)
    {
        if (!hero.Data.State.Equipment.TryGetValue("main-hand", out var main) || main.Item.Type != "weapon") return 0;
        var i = main.Item; var k = Weapons[i.Subtype].DamageK.Value!.Value.GetDouble();
        var damage = Rules.Curve((double)i.Level + design.GearHp.UpgradeStep * (double)i.UpgradeCount, (int)i.Rarity) * k * design.Combat.AttackPowerMult;
        return damage * (1 + hero.Combo * design.Combat.Combo.BonusPerHit) * (1 + hero.Stealth * design.Defence.Stealth.AttackMultAtFull);
    }

    internal void AddItem(CharacterState state, SavedItem item)
    {
        var copy = Rules.Copy(item);
        if (design.StackCap.Stackable.Contains(item.Type))
        {
            var stack = state.Bag.FirstOrDefault(i => i.Type == item.Type && i.Subtype == item.Subtype && i.Level == item.Level && i.Rarity == item.Rarity && i.Material == item.Material);
            if (stack is not null) { stack.Count += item.Count; return; }
        }
        state.Bag.Add(copy);
    }
    internal bool Commit(Hero h, CharacterState candidate)
    {
        if (catalog.ValidateBound("character-state", candidate).Count != 0) return false;
        h.Data.State = candidate; return true;
    }

    internal bool Equip(Hero hero, int index, string slot)
    {
        var old = hero.Data.State;
        if (index < 0 || index >= old.Bag.Count || old.Bag[index].Level > Rules.Power((int)old.Level)) return false;
        if (!slots.TryGetValue(slot, out var slotRule) || slotRule.AcceptsSubtypes.Value is { } subtypes && !subtypes.Contains(old.Bag[index].Subtype) || old.Bag[index].Type == "pet-food") return false;
        var candidate = Rules.Copy(old); var item = candidate.Bag[index]; candidate.Bag.RemoveAt(index);
        if (candidate.Equipment.Remove(slot, out var displaced)) candidate.Bag.Add(displaced.Item);
        candidate.Equipment.Add(slot, new SavedEquipmentEntry { Slot = slot, Item = item });
        if (catalog.ValidateBound("character-state", candidate).Count != 0) return false;
        hero.Data.State = candidate; Recalculate(hero); return true;
    }
    internal bool Unequip(Hero hero, string slot)
    {
        if (!hero.Data.State.Equipment.Remove(slot, out var entry)) return false;
        hero.Data.State.Bag.Add(entry.Item); Recalculate(hero); return true;
    }
    internal void GainKillXp(Hero hero, int level)
    {
        var p = design.Progression; var gap = new[] { p.GapMultRange.First, p.GapMultRange.Second };
        var xp = (int)(Rules.XpToNext(level) * p.KillFraction.GetDouble() * Math.Clamp(1 + p.GapPerLevel * (level - (int)hero.Data.State.Level), gap[0], gap[1]));
        hero.Data.State.Xp += xp;
        while (hero.Data.State.Level < int.MaxValue && hero.Data.State.Xp >= Rules.XpToNext((int)hero.Data.State.Level))
        {
            hero.Data.State.Xp -= Rules.XpToNext((int)hero.Data.State.Level); hero.Data.State.Level++;
            hero.Data.State.Banked += catalog.Get<StatsSource>("stats").AlphaCharacterFormulas.SkillPointsPerLevel;
            Recalculate(hero); if (p.HealOnLevelUp && hero.Alive) hero.Hp = hero.MaxHp;
        }
    }
    internal bool Belongs(Hero hero, string id)
    {
        if (!Abilities.TryGetValue(id, out var ability)) return false;
        if (ability.AlphaTree.Value is { } tree && tree.TryGetProperty("class", out var treeClass)) return treeClass.GetString() == hero.Data.State.ClassId;
        var owner = ability.Owner;
        return owner.ValueKind == System.Text.Json.JsonValueKind.String ? owner.GetString() is "all" || owner.GetString() == hero.Data.State.ClassId || owner.GetString() == hero.Data.State.Spec : owner.EnumerateArray().Any(v => v.GetString() == hero.Data.State.Spec || v.GetString() == hero.Data.State.ClassId);
    }
    internal bool Spend(Hero hero, string id)
    {
        if (hero.Data.State.Banked < 1 || !Belongs(hero, id) || !Abilities[id].AlphaTree.IsPresent) return false;
        var tree = Abilities[id].AlphaTree.Value!.Value;
        var needs = tree.GetProperty("needs").GetInt32(); var rank = tree.TryGetProperty("rank", out var ranked) ? ranked.GetInt32() : tree.TryGetProperty("skill-slot", out var slot) ? slot.GetInt32() : 0; var column = tree.GetProperty("column").GetString();
        if (needs > 0)
        {
            var previous = Abilities.FirstOrDefault(e => Belongs(hero, e.Key) && e.Value.AlphaTree.Value is { } t && t.GetProperty("column").GetString() == (column == "ultimate" ? "class" : column) && (t.TryGetProperty("rank", out var pr) ? pr.GetInt32() : t.TryGetProperty("skill-slot", out var ps) ? ps.GetInt32() : 0) == (column == "ultimate" ? 3 : rank - 1));
            if (previous.Value is null || hero.Points(previous.Key) < needs) return false;
        }
        hero.Data.State.Banked--;
        if (!hero.Data.State.Points.TryGetValue(id, out var investment)) hero.Data.State.Points.Add(id, investment = new SkillInvestment { Ability = id, Points = 0 });
        investment.Points++; return true;
    }
}
