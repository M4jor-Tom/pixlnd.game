using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pixlnd.Domain;

/// <summary>Reversible YAML source annotations, matching tests/ontology_source_contracts.py.</summary>
public static class SourceBinding
{
    public static JsonObject Bind(string source, JsonObject raw) => Walk(Root(source), raw, false).AsObject();
    public static JsonObject Unbind(string source, JsonObject bound) => Walk(Root(source), bound, true).AsObject();
    internal static string Root(string source) => DomainModel.Sources[source]?.Text("class")
        ?? throw new JsonException($"Undeclared source {source}; raw-copy fallback is forbidden");

    private static JsonNode Walk(string owner, JsonNode raw, bool inverse)
    {
        if (raw is not JsonObject) return raw.DeepClone();
        var result = raw.DeepClone().AsObject();
        var declaration = DomainModel.Class(owner)["declaration"]!;
        if (inverse) Children(owner, result, true);
        var entries = declaration.Annotation("source-map-entries");
        if (entries.Length > 0)
        {
            var fixedKeys = DomainModel.Slots(owner).Select(s => s.Text("jsonName"))
                .Where(k => k != entries).ToHashSet(StringComparer.Ordinal);
            if (inverse)
            {
                var mapped = Mapping(result[entries], fixedKeys);
                result.Remove(entries);
                foreach (var (key, value) in mapped)
                {
                    if (result.ContainsKey(key)) throw new JsonException($"Source reconstruction overwrites {key}");
                    result[key] = value?.DeepClone();
                }
            }
            else
            {
                var dynamic = new JsonObject();
                foreach (var key in result.Select(p => p.Key).Where(k => !fixedKeys.Contains(k)).ToArray())
                {
                    dynamic[key] = result[key]?.DeepClone();
                    result.Remove(key);
                }
                result[entries] = Entries(dynamic);
            }
        }
        foreach (var path in declaration.Annotation("source-map-paths").Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = path.Split('.');
            JsonNode? parent = result;
            foreach (var key in parts[..^1]) parent = parent is JsonObject obj ? obj[key] : null;
            if (parent is JsonObject container && container.ContainsKey(parts[^1]))
                container[parts[^1]] = inverse ? Mapping(container[parts[^1]]) : Entries(container[parts[^1]]);
        }
        if (!inverse) Children(owner, result, false);
        return result;
    }

    private static JsonArray Entries(JsonNode? raw)
    {
        if (raw is not JsonObject obj) throw new JsonException("Source keyed collection must be an object");
        return new JsonArray(obj.Select(p => (JsonNode)new JsonObject
        { ["key"] = p.Key, ["value"] = p.Value?.DeepClone() }).ToArray());
    }

    private static JsonObject Mapping(JsonNode? entries, HashSet<string>? fixedKeys = null)
    {
        if (entries is not JsonArray list) throw new JsonException("Bound keyed collection must be a list");
        var result = new JsonObject();
        foreach (var row in list)
        {
            if (row is not JsonObject obj || obj.Count != 2 || !obj.ContainsKey("key") || !obj.ContainsKey("value")
                || obj["key"] is not JsonValue keyValue || !keyValue.TryGetValue<string>(out var key)
                || result.ContainsKey(key) || fixedKeys?.Contains(key) == true)
                throw new JsonException("Duplicate, non-string, fixed-section or malformed bound entry key");
            result[key] = obj["value"]?.DeepClone();
        }
        return result;
    }

    private static void Children(string owner, JsonObject result, bool inverse)
    {
        foreach (var metadata in DomainModel.Slots(owner))
        {
            var key = metadata.Text("jsonName");
            if (!result.ContainsKey(key)) continue;
            var slot = metadata["induced"]!;
            if (slot.Annotation("source-literal-null").Length > 0)
            {
                if (!inverse && result[key] is null) result[key] = new JsonObject();
                else if (inverse && result[key] is JsonObject marker && marker.Count == 0) result[key] = null;
                else throw new JsonException($"{owner}.{key}: only literal null maps to source marker");
                continue;
            }
            var prefix = slot.Annotation("source-reference-prefix");
            if (prefix.Length > 0)
            {
                result[key] = Prefix(result[key], prefix, inverse);
                continue;
            }
            var mapRange = slot.Annotation("source-map-union-range");
            if (mapRange.Length > 0)
            {
                if (result[key] is JsonObject map) result[key] = Walk(mapRange, map, inverse);
                continue;
            }
            var positions = slot.Annotation("source-tuple-positions").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (positions.Length > 0)
            {
                result[key] = slot.Flag("multivalued") && result[key] is JsonArray values
                    ? new JsonArray(values.Select(v => Tuple(v, positions, inverse)).ToArray())
                    : Tuple(result[key], positions, inverse);
            }
            else if (slot.Flag("inlined") && DomainModel.Classes.ContainsKey(slot.Text("range")))
            {
                var range = slot.Text("range");
                if (slot.Flag("multivalued") && result[key] is JsonArray list)
                    result[key] = new JsonArray(list.Select(v => v is null ? null : Walk(range, v, inverse)).ToArray());
                else if (slot.Flag("multivalued") && result[key] is JsonObject map)
                    result[key] = new JsonObject(map.Select(p => KeyValuePair.Create(p.Key,
                        p.Value is null ? null : Walk(range, p.Value, inverse))));
                else if (!slot.Flag("multivalued") && result[key] is JsonNode value)
                    result[key] = Walk(range, value, inverse);
            }
        }
    }

    private static JsonNode? Prefix(JsonNode? value, string prefix, bool inverse)
    {
        if (value is JsonArray list) return new JsonArray(list.Select(v => Prefix(v, prefix, inverse)).ToArray());
        if (value is not JsonValue scalar || !scalar.TryGetValue<string>(out var text)) return value?.DeepClone();
        if (!inverse && !text.StartsWith(prefix, StringComparison.Ordinal))
            throw new JsonException("Source reference lacks declared literal prefix");
        return JsonValue.Create(inverse ? prefix + text : text[prefix.Length..]);
    }

    private static JsonNode? Tuple(JsonNode? value, string[] positions, bool inverse)
    {
        if (inverse && value is JsonObject obj)
        {
            if (!obj.Select(p => p.Key).ToHashSet().SetEquals(positions))
                throw new JsonException("Bound tuple requires exactly its declared positions");
            return new JsonArray(positions.Select(k => Tuple(obj[k], positions, true)).ToArray());
        }
        if (!inverse && value is JsonArray list)
        {
            if (list.Count != positions.Length) throw new JsonException("Raw tuple has wrong position count");
            return new JsonObject(positions.Select((key, i) => KeyValuePair.Create(key, Tuple(list[i], positions, false))));
        }
        if (inverse && value is JsonArray || !inverse && value is JsonObject)
            throw new JsonException("Tuple is not in its declared source/bound shape");
        return value?.DeepClone();
    }
}
