using System.Text.Json;
using Pixlnd.Domain;
using Pixlnd.Domain.Simulation;

internal static class ProgressionChecks
{
    internal static void Run(Catalog catalog)
    {
        var rules = new ItemRules(catalog);
        var world = new Expedition(catalog, 26879);
        var hero = world.CreateHero("hero-progression", "human", "warrior", "Alice");
        var armor = ItemRules.Item("chest-armor", "", "iron", 1);
        hero.Data.State.Bag.Add(armor);
        Check.Require(world.Equip(hero.Id, 1, "chest"), "Canonical iron armor must admit for warrior");
        Check.Require(hero.MaxHp > 260 && hero.Hp < hero.MaxHp, "Equip adds HP without healing");
        var bytes = JsonSerializer.Serialize(hero.Portable, DomainJson.CreateOptions()); var hp = hero.Hp;
        hero.Data.State.Bag.Add(ItemRules.Item("weapon", "wand", "wood", 1));
        var beforeReject = JsonSerializer.Serialize(hero.Portable, DomainJson.CreateOptions());
        Check.Require(!world.Equip(hero.Id, hero.Data.State.Bag.Count - 1, "main-hand") && beforeReject == JsonSerializer.Serialize(hero.Portable, DomainJson.CreateOptions()) && hero.Hp == hp, "Wrong class equip atomic");
        hero.Data.State.Bag.Add(ItemRules.Item("weapon", "greatsword", "iron", 100));
        beforeReject = JsonSerializer.Serialize(hero.Portable, DomainJson.CreateOptions());
        Check.Require(!world.Equip(hero.Id, hero.Data.State.Bag.Count - 1, "main-hand") && beforeReject == JsonSerializer.Serialize(hero.Portable, DomainJson.CreateOptions()), "Above-power equip atomic");
        hero.Data.State.Bag.Add(ItemRules.Item("weapon", "shield", "iron", 1));
        Check.Require(world.Equip(hero.Id, hero.Data.State.Bag.Count - 1, "off-hand"), "Shield equip");
        hero.Data.State.Bag.Add(ItemRules.Item("weapon", "greatsword", "iron", 1));
        Check.Require(!world.Equip(hero.Id, hero.Data.State.Bag.Count - 1, "main-hand"), "Two-handed conflict atomic");
        for (var kill = 0; kill < 6; kill++) rules.GainKillXp(hero, 1);
        Check.Require(hero.Data.State.Level == 2 && hero.Data.State.Xp == 9 && hero.Data.State.Banked == 2 && hero.Hp == hero.MaxHp, "XP overflow, points and level heal");
        Check.Require(!world.SpendSkill(hero.Id, "cyclone") && world.SpendSkill(hero.Id, "smash"), "Class skill prerequisite");
        hero.Data.State.Banked = 10;
        Check.Require(world.SpendSkill(hero.Id, "climbing"), "Shared root skill");
        Check.Require(!world.SpendSkill(hero.Id, "hang-gliding"), "Shared child requires five points");
        for (var i = 0; i < 4; i++) Check.Require(world.SpendSkill(hero.Id, "climbing"), "Climbing point");
        Check.Require(world.SpendSkill(hero.Id, "hang-gliding"), "Shared child opens");
        var rogue = world.CreateHero("hero-rogue", "elf", "rogue", "Rogue"); rogue.Data.State.Banked = 20;
        for (var i = 0; i < 5; i++) Check.Require(world.SpendSkill(rogue.Id, "intercept"), "Rogue first node");
        Check.Require(world.SpendSkill(rogue.Id, "sneak"), "Hybrid alpha-tree class overrides qualified historical owner strings");
        Check.Require(!world.SpendSkill(rogue.Id, "shadow-shooter"), "No historical sniper sneak unlock");
        Console.WriteLine("Progression: literal powers, XP overflow, class/shared skill chains, iron armor, atomic class/power/hand rejection and HP preservation passed.");
    }
}
