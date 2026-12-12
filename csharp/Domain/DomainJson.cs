using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Pixlnd.Domain.Serialization;

namespace Pixlnd.Domain;

/// <summary>Structural bound-model serialization, not source binding or domain admission.</summary>
public static class DomainJson
{
    public static JsonObject ParseObject(string json)
    {
        using var document = JsonDocument.Parse(json);
        CheckKeys(document.RootElement, "$");
        return JsonNode.Parse(json) as JsonObject ?? throw new JsonException("Source root must be an object");
    }

    private static void CheckKeys(JsonElement element, string path)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                if (!keys.Add(property.Name)) throw new JsonException($"{path}.{property.Name}: duplicate JSON key");
                CheckKeys(property.Value, path + "." + property.Name);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            int index = 0;
            foreach (var item in element.EnumerateArray()) CheckKeys(item, $"{path}[{index++}]");
        }
    }

    public static bool Equivalent(JsonNode? left, JsonNode? right)
    {
        if (left is JsonObject a && right is JsonObject b)
            return a.Count == b.Count && a.All(p => b.ContainsKey(p.Key) && Equivalent(p.Value, b[p.Key]));
        if (left is JsonArray x && right is JsonArray y)
            return x.Count == y.Count && x.Zip(y).All(pair => Equivalent(pair.First, pair.Second));
        if (left?.GetValueKind() == JsonValueKind.Number && right?.GetValueKind() == JsonValueKind.Number)
            return Validation.CompareNumbers(left, right) == 0;
        return JsonNode.DeepEquals(left, right);
    }

    public static JsonSerializerOptions CreateOptions()
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(info =>
        {
            foreach (var property in info.Properties)
            {
                var previous = property.ShouldSerialize;
                property.ShouldSerialize = (model, value) => (previous?.Invoke(model, value) ?? true)
                    && ImplicitKeys.ShouldWrite(model, property.Name, value);
            }
        });
        var options = new JsonSerializerOptions
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            TypeInfoResolver = resolver,
        };
        options.Converters.Add(new ExtraSlotsJsonConverterFactory());
        options.Converters.Add(new KeyedMapJsonConverterFactory());
        options.Converters.Add(new BigIntegerJsonConverter());
        options.Converters.Add(new OptionalJsonConverterFactory());
        options.Converters.Add(new RawEnumJsonConverterFactory());
        return options;
    }
}
