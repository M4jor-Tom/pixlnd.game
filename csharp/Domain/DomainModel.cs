using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pixlnd.Domain;

internal static class DomainModel
{
    internal static readonly JsonObject Manifest = Load();
    internal static JsonObject Classes => (JsonObject)Manifest["classes"]!;
    internal static JsonObject Enums => (JsonObject)Manifest["enums"]!;
    internal static JsonObject Sources => (JsonObject)Manifest["sources"]!;
    internal static JsonObject Class(string name) => (JsonObject)(Classes[name]
        ?? throw new JsonException($"Undeclared class {name}"));
    internal static IEnumerable<JsonObject> Slots(string name) => ((JsonObject)Class(name)["slots"]!)
        .Select(p => (JsonObject)p.Value!);
    internal static string Text(this JsonNode? node, string key) => node?[key]?.GetValue<string>() ?? "";
    internal static bool Flag(this JsonNode? node, string key) => node?[key]?.GetValue<bool>() == true;
    internal static string Annotation(this JsonNode node, string key)
        => node["annotations"]?[key]?["value"]?.ToString() ?? "";
    internal static Type Type(string name) => typeof(DomainModel).Assembly.GetType(
        Manifest.Text("namespace") + "." + Class(name).Text("csharpName"), throwOnError: true)!;

    private static JsonObject Load()
    {
        var assembly = typeof(DomainModel).Assembly;
        using var stream = assembly.GetManifestResourceStream(assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("domain-manifest.json", StringComparison.Ordinal)))!;
        return JsonNode.Parse(stream)!.AsObject();
    }
}
