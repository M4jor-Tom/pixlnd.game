using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Pixlnd.Domain;
using Pixlnd.Domain.Generated;

internal static class SaveChecks
{
    internal static void Run(Catalog catalog)
    {
        string[] witnesses = ["2147483648", "4294967295", "9007199254740993", "9223372036854775295"];
        foreach (var literal in witnesses)
        {
            var json = Character("hero-a", literal);
            var typed = catalog.ReadBound<CharacterState>("character-state", json);
            Check.Require(typed.Coins == BigInteger.Parse(literal), "Integer was narrowed or floated");
            var encoded = JsonSerializer.Serialize(typed, DomainJson.CreateOptions());
            Check.Require(encoded.Contains("\"coins\":" + literal, StringComparison.Ordinal), "Integer token changed");
            Check.Require(catalog.ValidateBound("character-state", typed).Count == 0, "Valid generated object rejected");
        }
        Check.Reject(() => catalog.ReadBound<CharacterState>("character-state", Character("a", "9223372036854775296")), "integer above declared bound");
        Check.Reject(() => catalog.ReadBound<CharacterState>("character-state", Character("a", "-1")), "negative coins");
        Check.Reject(() => catalog.ReadBound<CharacterState>("character-state", Character("a", "1.5")), "fractional integer");
        Check.Reject(() => catalog.ReadBound<CharacterState>("character-state", Character("a", "1e3")), "exponent integer");
        Check.Reject(() => catalog.ReadBound<CharacterState>("character-state", Character("a", "0").Replace("berserker", "unknown", StringComparison.Ordinal)), "unknown spec");
        Check.Reject(() => catalog.ReadBound<ExpeditionSessionHello>("expedition-session-hello", "{\"protocol\":2,\"ontology-hash\":\"bad\",\"hero\":\"a\"}"), "protocol version/hash");
        Check.Reject(() => catalog.ReadBound<ExpeditionIntent>("expedition-intent", "{\"session\":\"s\",\"sequence\":1,\"kind\":\"hit\"}"), "undeclared authoritative intent");
        Check.Reject(() => catalog.ReadBound<CharacterState>("character-state", Character("a").Replace("berserker", "sniper", StringComparison.Ordinal)), "wrong-class specialization");
        Check.Reject(() => catalog.ReadBound<ExpeditionIntent>("expedition-intent", "{\"session\":\"s\",\"sequence\":1,\"kind\":\"move\"}"), "missing intent payload");
        Check.Reject(() => catalog.ReadBound<ExpeditionIntent>("expedition-intent", "{\"session\":\"s\",\"sequence\":1,\"kind\":\"jump\",\"pressed\":true,\"target\":\"x\"}"), "wrong intent payload branch");
        Check.Reject(() => catalog.ReadBound<ExpeditionInnProposal>("expedition-inn-proposal", "{\"id\":\"p\",\"initiator\":\"a\",\"members\":[\"a\"],\"accepted\":[\"intruder\"]}"), "nonmember inn consent");
        var harvest = "{\"deposit\":\"sandstone-deposit\",\"resource\":\"sandstone\",\"quantity\":3}";
        catalog.ReadBound<DepositHarvest>("deposit-harvest", harvest);
        Check.Reject(() => catalog.ReadBound<DepositHarvest>("deposit-harvest", harvest.Replace(":3", ":4", StringComparison.Ordinal)), "deposit harvest quantity");
        Check.Reject(() => catalog.ReadBound<DepositHarvest>("deposit-harvest", harvest.Replace("\"sandstone\"", "\"iron-nugget\"", StringComparison.Ordinal)), "wrong deposit resource");
        CheckMatrices(catalog);
        CheckCheckpoint(catalog);
        CheckEquipment(catalog);
        CheckArmorMaterials(catalog);
        Console.WriteLine("Exact integers, source references, equipment, protocol payloads, consent, deposit quantity, matrix and multihero graph checks passed (no storage/lifecycle claim).");
    }

    private static void CheckMatrices(Catalog catalog)
    {
        var json = "{\"family\":\"camp\",\"ordinal\":0,\"centre\":[0,0],\"turn\":0,\"floor\":0,\"components\":[[0,0,4,4]],\"volumes\":[[0,0,0,4,4,4]],\"assignments\":[],\"entry\":[0,0],\"tier\":1}";
        var typed = catalog.ReadBound<SavedSiteLayout>("saved-site-layout", json);
        Check.Require(typed.Volumes[0].Count == 6, "Matrix shape lost");
        Check.Reject(() => catalog.ReadBound<SavedSiteLayout>("saved-site-layout", json.Replace("[0,0,0,4,4,4]", "[0,0]", StringComparison.Ordinal)), "matrix inner cardinality");
        Check.Reject(() => catalog.ReadBound<SavedSiteLayout>("saved-site-layout", json.Replace("[[0,0,0,4,4,4]]", "4", StringComparison.Ordinal)), "matrix scalar");
    }

    private static void CheckCheckpoint(Catalog catalog)
    {
        var checkpoint = new JsonObject
        {
            ["version"] = 1,
            ["checkpoint-id"] = "checkpoint-a",
            ["world"] = DomainJson.ParseObject("{\"world_id\":\"world-a\",\"seed\":9007199254740993,\"clock\":0,\"elapsed\":0,\"lands\":{},\"vendors\":{},\"sites\":{},\"mobs\":{},\"characters\":{}}"),
            ["residents"] = new JsonArray(),
            ["personal-worlds"] = new JsonArray(),
            ["exploration"] = new JsonArray(new JsonObject { ["x"] = 2147483648L, ["y"] = -2147483649L }),
            ["permanent-sources"] = new JsonArray(),
            ["improvements"] = new JsonArray(),
            ["realms"] = new JsonArray(),
            ["travel-points"] = new JsonArray(),
        };
        foreach (var id in new[] { "hero-a", "hero-b" })
        {
            var location = DomainJson.ParseObject("{\"character\":\"" + id + "\",\"position\":[0,0,0],\"respawn\":[0,0,0]}");
            checkpoint["world"]!["characters"]![id] = location.DeepClone();
            checkpoint["residents"]!.AsArray().Add(new JsonObject
            {
                ["state"] = DomainJson.ParseObject(Character(id, "9007199254740993")),
                ["race"] = "human",
                ["name"] = "Hero",
                ["gender"] = "male",
                ["appearance"] = new JsonObject { ["id"] = "appearance-" + id, ["hair-rgb"] = new JsonArray(1, 2, 3) },
                ["known-recipes"] = new JsonArray("iron-cube"),
                ["key-items"] = new JsonArray("reins"),
                ["artifact-origin-realms"] = new JsonArray(),
                ["artifacts"] = new JsonArray(),
                ["platinum"] = 0,
                ["pets"] = new JsonArray(),
                ["active-pet"] = null,
            });
            checkpoint["personal-worlds"]!.AsArray().Add(new JsonObject
            {
                ["character"] = id,
                ["world"] = "world-a",
                ["location"] = location,
                ["discovered-lands"] = new JsonArray(),
                ["discovered-portals"] = new JsonArray(),
                ["discovered-shrines"] = new JsonArray(),
                ["discovered-flight-points"] = new JsonArray(),
                ["lore"] = new JsonArray(),
                ["claims"] = new JsonArray(),
            });
        }
        checkpoint["residents"]![0]!["artifact-origin-realms"]!.AsArray().Add(new JsonObject
        { ["id"] = "realm-elsewhere", ["world"] = "previous-world" });
        checkpoint["residents"]![0]!["artifacts"]!.AsArray().Add(DomainJson.ParseObject(
            "{\"id\":\"artifact-a\",\"origin-realm\":\"realm-elsewhere\",\"traversal-kind\":\"climb_speed\",\"raises-stat\":[\"attack-power\",\"hp\",\"climb-speed\"]}"));
        var original = checkpoint.ToJsonString();
        var typed = catalog.ReadBound<ExpeditionCheckpoint>("expedition-checkpoint", original);
        var exported = JsonSerializer.SerializeToNode(typed, DomainJson.CreateOptions());
        Check.Require(DomainJson.Equivalent(checkpoint, exported), "Multihero typed checkpoint roundtrip lost data");
        Check.Require(typed.World.Seed == BigInteger.Parse("9007199254740993") && typed.Residents.Count == 2, "Seed or residents lost");
        void Invalid(Action<JsonObject> mutate, string message)
        {
            var copy = checkpoint.DeepClone().AsObject(); mutate(copy);
            Check.Reject(() => catalog.ReadBound<ExpeditionCheckpoint>("expedition-checkpoint", copy.ToJsonString()), message);
            Check.Require(checkpoint.ToJsonString() == original, "Validation mutated the original graph");
        }
        Invalid(c => c["residents"]!.AsArray().Add(c["residents"]![0]!.DeepClone()), "duplicate resident");
        Invalid(c => c["personal-worlds"]!.AsArray().RemoveAt(0), "partial personal graph");
        Invalid(c => c["personal-worlds"]![0]!["world"] = "same-seed-other-world", "wrong saved world identity");
        Invalid(c => c["personal-worlds"]![0]!["claims"]!.AsArray().Add(DomainJson.ParseObject("{\"character\":\"hero-a\",\"world\":\"world-a\",\"source-kind\":\"artifact\",\"source-key\":\"missing\"}")), "missing claim source");
        Invalid(c => c["residents"]![0]!["active-pet"] = "not-owned", "foreign active pet");
        Invalid(c => c["residents"]![0]!["hp"] = 1, "portable transient HP");
        Invalid(c => c["residents"]![0]!["artifact-origin-realms"] = new JsonArray(), "partial portable artifact origin graph");
        Invalid(c => c["residents"]![0]!["known-recipes"] = new JsonArray("unknown-recipe"), "unknown known recipe");
        Invalid(c => c["personal-worlds"]![0]!["discovered-shrines"] = new JsonArray("unknown-shrine"), "missing travel point");
        Invalid(c => c["personal-worlds"]![0]!["lore"]!.AsArray().Add(new JsonObject { ["realm"] = "unknown", ["progress"] = 10 }), "missing lore realm");
    }

    private static void CheckEquipment(Catalog catalog)
    {
        var json = DomainJson.ParseObject(Character("hero-a"));
        JsonObject Item(string subtype) => DomainJson.ParseObject("{\"type\":\"weapon\",\"subtype\":\"" + subtype + "\",\"material\":\"iron\",\"rarity\":0,\"level\":1,\"upgrade_count\":0,\"modifier\":0,\"minus_modifier\":0,\"count\":1}");
        json["equipment"]!["main-hand"] = new JsonObject { ["slot"] = "main-hand", ["item"] = Item("sword") };
        catalog.ReadBound<CharacterState>("character-state", json.ToJsonString());
        json["equipment"]!["main-hand"]!["item"]!["subtype"] = "wand";
        Check.Reject(() => catalog.ReadBound<CharacterState>("character-state", json.ToJsonString()), "wrong-class equipped weapon");
        json["equipment"]!["main-hand"]!["item"]!["subtype"] = "greatsword";
        json["equipment"]!["off-hand"] = new JsonObject { ["slot"] = "off-hand", ["item"] = Item("shield") };
        Check.Reject(() => catalog.ReadBound<CharacterState>("character-state", json.ToJsonString()), "two-hand conflict");
        json["equipment"]!.AsObject().Remove("main-hand");
        catalog.ReadBound<CharacterState>("character-state", json.ToJsonString());
        json["equipment"]!["off-hand"]!["slot"] = "main-hand";
        Check.Reject(() => catalog.ReadBound<CharacterState>("character-state", json.ToJsonString()), "key/body mismatch");
    }

    private static void CheckArmorMaterials(Catalog catalog)
    {
        var json = DomainJson.ParseObject(Character("armor-hero"));
        json["equipment"]!["chest"] = DomainJson.ParseObject("{\"slot\":\"chest\",\"item\":{\"type\":\"chest-armor\",\"subtype\":\"\",\"material\":\"iron\",\"rarity\":0,\"level\":1,\"upgrade_count\":0,\"modifier\":0,\"minus_modifier\":0,\"count\":1}}");
        catalog.ReadBound<CharacterState>("character-state", json.ToJsonString());
        json["class_id"] = "mage"; json["spec"] = "fire-mage";
        Check.Reject(() => catalog.ReadBound<CharacterState>("character-state", json.ToJsonString()), "iron armor on mage");
        json["equipment"]!["chest"]!["item"]!["material"] = "silk";
        catalog.ReadBound<CharacterState>("character-state", json.ToJsonString());
    }

    internal static string Character(string id, string coins = "0") => "{\"id\":\"" + id
        + "\",\"class_id\":\"warrior\",\"spec\":\"berserker\",\"level\":1,\"xp\":0,\"banked\":0,\"coins\":" + coins
        + ",\"points\":{},\"bag\":[],\"equipment\":{}}";
}
