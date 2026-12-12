using System.Text.Json.Nodes;

namespace Pixlnd.Domain;

internal static class ContextReferences
{
    internal static Validation Validator(Dictionary<string, HashSet<string>> catalogs, string owner, JsonNode bound)
    {
        var ids = new Dictionary<string, HashSet<string>>(catalogs, StringComparer.Ordinal);
        static string? Text(JsonNode? node) => node is JsonValue scalar && scalar.TryGetValue<string>(out var text) ? text : null;
        static IEnumerable<JsonObject> Rows(JsonNode? node) => node is JsonArray array ? array.OfType<JsonObject>() : [];
        static HashSet<string> Values(IEnumerable<string?> values) => values.Where(s => s is not null).Select(s => s!).ToHashSet(StringComparer.Ordinal);
        var heroes = owner == "portable-character-save" ? new[] { bound.AsObject() }
            : owner == "expedition-checkpoint" ? Rows(bound["residents"]) : [];
        if (owner is "portable-character-save" or "expedition-checkpoint")
        {
            ids["realm"] = Values(heroes.SelectMany(h => Rows(h["artifact-origin-realms"]).Select(r => Text(r["id"]))));
            ids["pet"] = Values(heroes.SelectMany(h => Rows(h["pets"]).Select(p => Text(p["id"]))));
            ids["artifact"] = Values(heroes.SelectMany(h => Rows(h["artifacts"]).Select(a => Text(a["id"]))));
        }
        if (owner == "expedition-checkpoint")
        {
            ids["player-character"] = Values(heroes.Select(h => h["state"] is JsonObject state ? Text(state["id"]) : null));
            ids["world"] = Values([bound["world"] is JsonObject world ? Text(world["world_id"]) : null]);
            ids["land"] = bound["world"] is JsonObject w && w["lands"] is JsonObject lands
                ? lands.Select(p => p.Key).ToHashSet(StringComparer.Ordinal) : new HashSet<string>(StringComparer.Ordinal);
            ids["poi"] = Values(Rows(bound["travel-points"]).Select(p => Text(p["id"])));
        }
        return new Validation(ids);
    }
}
