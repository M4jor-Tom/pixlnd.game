using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Pixlnd.Domain.Serialization;

internal static class ImplicitKeys
{
    private static readonly ConditionalWeakTable<object, Dictionary<string, object?>> Values = new();
    internal static void Mark(object model, string name, object? value) => Values.GetOrCreateValue(model)[name] = value;
    internal static bool ShouldWrite(object model, string name, object? value)
        => !Values.TryGetValue(model, out var fields) || !fields.TryGetValue(name, out var implicitValue) || !Equals(implicitValue, value);
}

/// <summary>LinkML keyed bodies may omit their implied key; remember presence without retaining raw payloads.</summary>
public sealed class KeyedMapJsonConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type type) => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Dictionary<,>)
        && type.GetGenericArguments()[0] == typeof(string) && type.GetGenericArguments()[1].Namespace == "Pixlnd.Domain.Generated"
        && Keys(type.GetGenericArguments()[1]).Length > 0;

    private static JsonObject[] Keys(Type type)
    {
        var owner = DomainModel.Classes.First(p => p.Value.Text("csharpName") == type.Name).Key;
        return DomainModel.Slots(owner).Where(s => s["induced"].Flag("key") || s["induced"].Flag("identifier")).ToArray();
    }

    public override JsonConverter CreateConverter(Type type, JsonSerializerOptions options)
        => (JsonConverter)Activator.CreateInstance(typeof(KeyedMapConverter<>).MakeGenericType(type.GetGenericArguments()[1]))!;

    private sealed class KeyedMapConverter<T> : JsonConverter<Dictionary<string, T>> where T : class
    {
        private static readonly JsonObject Key = Keys(typeof(T)).Single();
        private static readonly string JsonName = Key.Text("jsonName");
        private static readonly PropertyInfo Property = typeof(T).GetProperty(Key.Text("property"))!;
        public override Dictionary<string, T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using var document = JsonDocument.ParseValue(ref reader);
            if (document.RootElement.ValueKind != JsonValueKind.Object) throw new JsonException("Expected keyed object");
            var result = new Dictionary<string, T>(StringComparer.Ordinal);
            foreach (var field in document.RootElement.EnumerateObject())
            {
                var body = DomainJson.ParseObject(field.Value.GetRawText());
                bool implied = !body.ContainsKey(JsonName);
                if (implied) body[JsonName] = Property.PropertyType == typeof(string) || Property.PropertyType.IsEnum
                    ? JsonValue.Create(field.Name) : JsonNode.Parse(field.Name);
                var model = JsonSerializer.Deserialize<T>(body, options) ?? throw new JsonException("Null keyed body");
                if (implied) ImplicitKeys.Mark(model, JsonName, Property.GetValue(model));
                if (!result.TryAdd(field.Name, model)) throw new JsonException("Duplicate keyed entry");
            }
            return result;
        }

        public override void Write(Utf8JsonWriter writer, Dictionary<string, T> value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            foreach (var (key, model) in value)
            {
                writer.WritePropertyName(key);
                JsonSerializer.Serialize(writer, model, options);
            }
            writer.WriteEndObject();
        }
    }
}
