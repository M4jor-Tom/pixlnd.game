using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Pixlnd.Domain;
using Pixlnd.Domain.Generated;

var options = DomainJson.CreateOptions();
CheckManifest();
CheckIntegerWire();
CheckOptionalAndUnions();
CheckCollectionsAndReferences();
Require(typeof(SavedSite).GetProperty("Volumes")!.PropertyType == typeof(List<List<double>>),
    "Declared two-dimensional save volumes were narrowed to a scalar");
Require(typeof(SavedSiteLayout).GetProperty("Components")!.PropertyType == typeof(List<List<double>>),
    "Declared two-dimensional layout components were narrowed to a scalar");
Console.WriteLine("Generation wire checks passed (structural only; not source or semantic admission).");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Reject(Action action, string message)
{
    try { action(); }
    catch (JsonException) { return; }
    throw new InvalidOperationException(message);
}

static string CSharpType(Type type)
{
    type = Nullable.GetUnderlyingType(type) ?? type;
    if (type == typeof(string)) return "string";
    if (type == typeof(bool)) return "bool";
    if (type == typeof(float)) return "float";
    if (type == typeof(double)) return "double";
    if (type == typeof(decimal)) return "decimal";
    if (type.IsGenericType)
        return "global::" + type.GetGenericTypeDefinition().FullName!.Split('`')[0] + "<"
            + string.Join(", ", type.GetGenericArguments().Select(CSharpType)) + ">";
    return type.Namespace == "Pixlnd.Domain.Generated" ? type.Name : "global::" + type.FullName;
}

void CheckManifest()
{
    var assembly = typeof(WorldState).Assembly;
    using var stream = assembly.GetManifestResourceStream(assembly.GetManifestResourceNames()
        .Single(name => name.EndsWith("domain-manifest.json", StringComparison.Ordinal)))!;
    using var doc = JsonDocument.Parse(stream);
    var root = doc.RootElement;
    var classes = root.GetProperty("classes");
    var enums = root.GetProperty("enums");
    var types = assembly.GetTypes().Where(type => type.Namespace == "Pixlnd.Domain.Generated").ToArray();
    Require(types.Count(type => type.IsClass) == classes.EnumerateObject().Count(), "Class count differs from manifest");
    Require(types.Count(type => type.IsEnum) == enums.EnumerateObject().Count(), "Enum count differs from manifest");
    foreach (var entry in classes.EnumerateObject())
    {
        var type = assembly.GetType("Pixlnd.Domain.Generated." + entry.Value.GetProperty("csharpName").GetString())!;
        Require(type is not null, $"Missing compiled class {entry.Name}");
        var properties = type!.GetProperties();
        var slots = entry.Value.GetProperty("slots");
        Require(properties.Length == slots.EnumerateObject().Count() + (entry.Value.GetProperty("extraSlots").ValueKind == JsonValueKind.Null ? 0 : 1), $"Slot count {entry.Name}");
        var jsonNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var slot in slots.EnumerateObject())
        {
            var metadata = slot.Value;
            var property = type.GetProperty(metadata.GetProperty("property").GetString()!)!;
            var jsonName = property.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name;
            Require(jsonNames.Add(jsonName), $"Duplicate JSON key {entry.Name}/{jsonName}");
            Require(jsonName == metadata.GetProperty("jsonName").GetString(), $"Alias {entry.Name}/{slot.Name}");
            var required = metadata.GetProperty("required").GetBoolean();
            Require(property.IsDefined(typeof(RequiredMemberAttribute)) == required, $"Required {entry.Name}/{slot.Name}");
            var propertyType = property.PropertyType;
            if (!required)
            {
                Require(propertyType.IsGenericType && propertyType.GetGenericTypeDefinition() == typeof(Optional<>),
                    $"Optional presence {entry.Name}/{slot.Name}");
                propertyType = propertyType.GetGenericArguments()[0];
            }
            Require(CSharpType(propertyType) == metadata.GetProperty("csharpType").GetString(),
                $"Compiled range {entry.Name}/{slot.Name}: {propertyType}");
        }
    }
    foreach (var entry in enums.EnumerateObject())
    {
        var type = assembly.GetType("Pixlnd.Domain.Generated." + entry.Value.GetProperty("csharpName").GetString())!;
        foreach (var value in entry.Value.GetProperty("values").EnumerateObject())
        {
            var constant = Enum.Parse(type, value.Value.GetString()!);
            var json = JsonSerializer.Serialize(constant, type, options);
            Require(JsonSerializer.Deserialize<string>(json) == value.Name, $"Raw enum {entry.Name}");
            Require(constant.Equals(JsonSerializer.Deserialize(json, type, options)), $"Enum roundtrip {entry.Name}");
        }
        Reject(() => JsonSerializer.Deserialize("0", type, options), "Numeric enum accepted");
        Reject(() => JsonSerializer.Deserialize("\"not-a-label\"", type, options), "Unknown enum accepted");
    }
    Require(typeof(InitialPopulatedRuinsAssembly).GetProperty("Rooms")!.PropertyType == typeof(List<InitialPopulatedRuinsRoom>),
        "Inherited rooms range was erased");
    Require(typeof(PlayerCharacter).GetProperty("Race")!.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name == "race",
        "Inherited child alias was erased");
    Require(typeof(PlayerCharacter).GetProperty("Name")!.IsDefined(typeof(RequiredMemberAttribute)), "Child requiredness erased");
    Console.WriteLine($"Compiled manifest: {classes.EnumerateObject().Count()} classes, {enums.EnumerateObject().Count()} enums; every induced property checked.");
}

void CheckIntegerWire()
{
    string[] witnesses = ["2147483648", "4294967295", "9007199254740993", "9223372036854775295",
        "9223372036854775807", "-9223372036854775808", "18446744073709551616"];
    foreach (var integer in witnesses)
    {
        var json = "{\"world_id\":\"wire-test\",\"seed\":" + integer
            + ",\"clock\":0,\"elapsed\":0,\"lands\":{},\"vendors\":{},\"sites\":{},\"mobs\":{},\"characters\":{}}";
        var world = JsonSerializer.Deserialize<WorldState>(json, options)!;
        Require(world.Seed == BigInteger.Parse(integer, System.Globalization.CultureInfo.InvariantCulture), "Integer narrowed");
        using var encoded = JsonDocument.Parse(JsonSerializer.Serialize(world, options));
        Require(encoded.RootElement.GetProperty("seed").GetRawText() == integer, "Integer rounded or stringified");
    }
    foreach (var invalid in new[] { "1.5", "1e3", "\"9007199254740993\"", "true", "null" })
        Reject(() => JsonSerializer.Deserialize<BigInteger>(invalid, options), "Invalid integer token accepted: " + invalid);
    Reject(() => JsonSerializer.Deserialize<WorldState>("{}", options), "Missing required fields accepted");
    Reject(() => JsonSerializer.Deserialize<SourceResourceAmounts>("{\"unknown\":1}", options), "Unknown fields erased");
}

void CheckOptionalAndUnions()
{
    var absent = JsonSerializer.Deserialize<SourceResourceAmounts>("{}", options)!;
    Require(!absent.Mp.IsPresent && JsonSerializer.Serialize(absent, options) == "{}", "Absence changed");
    var explicitNull = JsonSerializer.Deserialize<SourceResourceAmounts>("{\"mp\":null}", options)!;
    Require(explicitNull.Mp.IsPresent && explicitNull.Mp.Value is null, "Explicit null became absence");
    Require(JsonSerializer.Serialize(explicitNull, options) == "{\"mp\":null}", "Null omitted");
    foreach (var literal in new[] { "9007199254740993", "\"qualified cost\"" })
    {
        var decoded = JsonSerializer.Deserialize<SourceResourceAmounts>("{\"mp\":" + literal + "}", options)!;
        Require(decoded.Mp.Value!.Value.GetRawText() == literal, "Union payload changed");
        Require(JsonSerializer.Serialize(decoded, options) == "{\"mp\":" + literal + "}", "Union stringified");
    }
    var objectUnion = JsonSerializer.Deserialize<GeneratorMovesetEntry>("{\"key\":\"test\",\"value\":{\"as\":\"sword\"}}", options)!;
    Require(objectUnion.Value.ValueKind == JsonValueKind.Object, "Object union stringified");
    Require(objectUnion.Value.GetProperty("as").GetString() == "sword", "Object branch lost");
    var optionalInteger = JsonSerializer.Deserialize<BlockScale>("{\"alpha-zone-blocks\":9007199254740993}", options)!;
    Require(optionalInteger.AlphaZoneBlocks.IsPresent && optionalInteger.AlphaZoneBlocks.Value == BigInteger.Parse("9007199254740993"),
        "Optional integer narrowed");
    var zero = JsonSerializer.Deserialize<BlockScale>("{\"alpha-zone-blocks\":0}", options)!;
    Require(JsonSerializer.Serialize(zero, options) == "{\"alpha-zone-blocks\":0}", "Present zero became absence");
    var nullInteger = JsonSerializer.Deserialize<BlockScale>("{\"alpha-zone-blocks\":null}", options)!;
    Require(nullInteger.AlphaZoneBlocks.IsPresent && nullInteger.AlphaZoneBlocks.Value is null,
        "Optional integer null became absence");
    var empty = JsonSerializer.Deserialize<EconomyShopRow>("{\"roaming\":false,\"versions\":[]}", options)!;
    using var emptyJson = JsonDocument.Parse(JsonSerializer.Serialize(empty, options));
    Require(!emptyJson.RootElement.GetProperty("roaming").GetBoolean(), "Present false became absence");
    Require(emptyJson.RootElement.GetProperty("versions").GetArrayLength() == 0, "Empty list became absence");
}

void CheckCollectionsAndReferences()
{
    const string json = """
        {"threat":{"hero-A":{"player":"hero-A","amount":9007199254740993}},"order":{},"provoked":{},
         "next_order":4294967295,"current":"hero-A","taunt":"","taunt_left":0,"returning":false}
        """;
    var combat = JsonSerializer.Deserialize<SavedCombat>(json, options)!;
    Require(combat.Threat["hero-A"].Player == "hero-A", "Reference expanded instead of ID");
    Require(combat.Threat["hero-A"].Amount.GetRawText() == "9007199254740993", "Map value lost integer precision");
    using var encoded = JsonDocument.Parse(JsonSerializer.Serialize(combat, options));
    Require(encoded.RootElement.GetProperty("threat").ValueKind == JsonValueKind.Object, "Keyed map became list");
    var pair = JsonSerializer.Deserialize<SourceIntegerPair>("{\"first\":4294967295,\"second\":2147483648}", options)!;
    Require(pair.First > pair.Second, "Tuple position order changed");
    var ordered = new List<SourceIntegerPair> { pair, new() { First = -1, Second = -2 } };
    var roundtrip = JsonSerializer.Deserialize<List<SourceIntegerPair>>(JsonSerializer.Serialize(ordered, options), options)!;
    Require(roundtrip[0].First == pair.First && roundtrip[1].First == -1, "List order changed");
}
