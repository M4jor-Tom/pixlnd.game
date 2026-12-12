using System.Text.Json.Nodes;
using Pixlnd.Domain;
using Pixlnd.Domain.Generated;

internal static class DomainChecks
{
    internal static void Run(Catalog catalog, Dictionary<string, string> sources, string? oracle)
    {
        Check.Require(catalog.SourceNames.ToHashSet().SetEquals(sources.Keys), "Whole source set mismatch");
        foreach (var (name, raw) in sources)
        {
            var exported = catalog.ExportSource(name);
            Check.Require(DomainJson.Equivalent(exported, DomainJson.ParseObject(raw)), $"Raw roundtrip failed: {name}");
            if (oracle is not null)
            {
                var expected = DomainJson.ParseObject(File.ReadAllText(Path.Combine(oracle, name + ".json")));
                Check.Require(DomainJson.Equivalent(SourceBinding.Bind(name, exported), expected), $"Existing Python binder differs: {name}");
            }
        }
        Check.Require(catalog.Generators.Design.Movement.Climb.Speed.GetDouble() == 3, "Actual typed climbing config not bound");
        var copy = catalog.Generators;
        copy.Design.Movement.Climb.Speed = System.Text.Json.JsonSerializer.SerializeToElement(-1);
        Check.Require(catalog.ValidateBound("generators-source", copy).Count > 0, "Generated-object boundary did not validate");
        Check.Require(catalog.Generators.Design.Movement.Climb.Speed.GetDouble() > 0, "Caller mutated admitted catalog");
        var ui = catalog.Get<UiSource>("ui");
        Check.Require(ui.Hud["portrait"].Key == "portrait", "Implicit keyed identity was not typed");
        ui.Hud["portrait"].Key = "wrong";
        Check.Require(catalog.ValidateBound("ui-source", ui).Count > 0, "Implicit-key presence hid a modified identity");
        Check.Require(catalog.Get<CreatureFamiliesSource>("creature-families").ForestDungeonRosters.AdditionalProperties.Count > 0,
            "Schema-declared typed extra slots were lost");
        var creatures = catalog.Get<CreaturesSource>("creatures").Entries;
        Check.Require(creatures.Single(c => c.Key == "skeleton-dog").Value.Tame is { IsPresent: true, Value: null }
            && creatures.Any(c => !c.Value.Tame.IsPresent), "Explicit null and absence were conflated");
        Missing(sources, "classes"); Missing(sources, "generators");
        Mutate(sources, "generators", r => r.Remove("design"), "missing design");
        Mutate(sources, "generators", r => r["design"]!.AsObject().Remove("consumables"), "missing healing channel design");
        Mutate(sources, "generators", r => r["design"]!["consumables"]!["potion-channel-s"] = 0, "zero healing duration");
        Mutate(sources, "generators", r => r["design"]!["movement"]!["climb"]!["speed"] = -1, "negative speed");
        Mutate(sources, "generators", r => r["design"]!["defence"]!["dodge"]!["stamina"] = 100000, "cross-config semantic predicate");
        Mutate(sources, "generators", r => r["design"]!["movesets"]!.AsObject().Remove("sword"), "required moveset membership");
        Mutate(sources, "generators", r => r["design"]!["status-effects"]!["poison"] = new JsonObject { ["duration"] = 1 }, "wrong conditional payload");
        Mutate(sources, "terrain-features", r => r["mountain"]!["named"] = new JsonArray(1, 2), "wrong union branch");
        Mutate(sources, "specializations", r => r["berserker"]!["class"] = "bard", "dangling class ID");
        Mutate(sources, "deposits", r => r["sandstone-deposit"]!["yields"] = "unknown", "dangling resource ID");
        Mutate(sources, "deposits", r => r["sandstone-deposit"]!["yields"] = "ranger", "wrong resource kind");
        Mutate(sources, "creatures", r => r["collie"]!["tame"] = "waffle", "food reciprocity");
        Mutate(sources, "races", r => r["human"]!["bogus"] = true, "undeclared field");
        Mutate(sources, "pet-food", r => r["foods"] = new JsonArray(), "malformed nested catalog");
        Mutate(sources, "rulesets", r => r["ruleset-hybrid"] = 1, "malformed default bundle");
        Mutate(sources, "creatures", r => r["collie"]!["aid"] = true, "malformed semantic input");
        Mutate(sources, "generators", r => r["boss"]!["arena-waves"] = new JsonArray(new JsonArray("white")), "wrong positional tuple length");
        Mutate(sources, "weapon-types", r => r["bracelet"]!["alpha-attack-ids"]!["fireball"] = true, "wrong extra-slot union value");
        var wideRaw = DomainJson.ParseObject(sources["weapon-types"]);
        wideRaw["bracelet"]!["alpha-attack-ids"]!["fireball"] = 9007199254740993L;
        var wide = Catalog.LoadSources(new Dictionary<string, string>(sources) { ["weapon-types"] = wideRaw.ToJsonString() });
        Check.Require(DomainJson.Equivalent(wideRaw, wide.ExportSource("weapon-types")), "Extra-slot integer union was floated");
        Check.Require(wide.DataHash != catalog.DataHash && catalog.DataHash.Length == 64, "Admitted-data fingerprint ignored a source change");
        Mutate(sources, "rulesets", r => r["ruleset-hybrid"]!.AsObject().Remove("default"), "missing hybrid default");
        var multi = new Dictionary<string, string>(sources);
        multi.Remove("classes"); multi.Remove("generators");
        try { Catalog.LoadSources(multi); throw new InvalidOperationException("Accepted missing catalogs"); }
        catch (DomainAdmissionException error)
        {
            Check.Require(error.Errors.Any(e => e.StartsWith("classes:", StringComparison.Ordinal))
                && error.Errors.Any(e => e.StartsWith("generators:", StringComparison.Ordinal)), "Earlier diagnostics were lost");
        }
        var badJson = new Dictionary<string, string>(sources) { ["classes"] = "{\"a\":1,\"a\":2}" };
        Check.Reject(() => Catalog.LoadSources(badJson), "duplicate JSON keys", "classes:");
        Check.Reject(() => SourceBinding.Unbind("classes", new JsonObject
        {
            ["entries"] = new JsonArray(
            new JsonObject { ["key"] = "warrior", ["value"] = 1 }, new JsonObject { ["key"] = "warrior", ["value"] = 2 })
        }), "duplicate bound keys");
        Check.Reject(() => SourceBinding.Bind("not-a-source", new JsonObject()), "raw-copy fallback");
        Mutate(sources, "generators", r => r["design"]!["settlement"]!["inn"]!["sleep"]!["hours"] = new JsonArray(18), "wrong hours cardinality");
        Console.WriteLine($"Admitted catalog hash: {catalog.DataHash}");
        Console.WriteLine($"Whole-catalog raw/bound/typed/bound/raw roundtrips: {sources.Count}; oracle={(oracle is null ? "not supplied" : "all matched")}; admission negatives passed.");
    }

    private static void Missing(Dictionary<string, string> sources, string name)
    {
        var changed = new Dictionary<string, string>(sources); changed.Remove(name);
        Check.Reject(() => Catalog.LoadSources(changed), "missing " + name, name + ":");
    }

    private static void Mutate(Dictionary<string, string> sources, string name, Action<JsonObject> mutate, string message)
    {
        var changed = new Dictionary<string, string>(sources);
        var raw = DomainJson.ParseObject(changed[name]); mutate(raw); changed[name] = raw.ToJsonString();
        Check.Reject(() => Catalog.LoadSources(changed), message, name);
    }
}
