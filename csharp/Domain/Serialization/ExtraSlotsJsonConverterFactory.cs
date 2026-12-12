using System.Collections;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Pixlnd.Domain.Serialization;

/// <summary>Only schema-declared extra slots; values remain their generated CLR types.</summary>
public sealed class ExtraSlotsJsonConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type type) => type.Namespace == "Pixlnd.Domain.Generated"
        && type.GetProperty("AdditionalProperties") is not null;
    public override JsonConverter CreateConverter(Type type, JsonSerializerOptions options)
        => (JsonConverter)Activator.CreateInstance(typeof(ExtraSlotsConverter<>).MakeGenericType(type))!;

    private sealed class ExtraSlotsConverter<T> : JsonConverter<T> where T : class, new()
    {
        private static readonly PropertyInfo Extra = typeof(T).GetProperty("AdditionalProperties")!;
        private static readonly Type ValueType = Extra.PropertyType.GetGenericArguments()[1];
        private static readonly Dictionary<string, PropertyInfo> Fields = typeof(T).GetProperties()
            .Where(p => p.GetCustomAttribute<JsonPropertyNameAttribute>() is not null)
            .ToDictionary(p => p.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name, StringComparer.Ordinal);

        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using var document = JsonDocument.ParseValue(ref reader);
            if (document.RootElement.ValueKind != JsonValueKind.Object) throw new JsonException("Expected typed extra-slot object");
            var result = new T();
            var extra = (IDictionary)Extra.GetValue(result)!;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var field in document.RootElement.EnumerateObject())
            {
                if (!seen.Add(field.Name)) throw new JsonException("Duplicate extra-slot key");
                if (Fields.TryGetValue(field.Name, out var property))
                    property.SetValue(result, JsonSerializer.Deserialize(field.Value, property.PropertyType, options));
                else extra.Add(field.Name, JsonSerializer.Deserialize(field.Value, ValueType, options));
            }
            foreach (var (key, property) in Fields)
                if (property.IsDefined(typeof(System.Runtime.CompilerServices.RequiredMemberAttribute)) && !seen.Contains(key))
                    throw new JsonException($"Missing required {key}");
            return result;
        }

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            foreach (var (key, property) in Fields)
            {
                var field = property.GetValue(value);
                if (property.GetCustomAttribute<JsonIgnoreAttribute>()?.Condition == JsonIgnoreCondition.WhenWritingDefault
                    && Equals(field, Activator.CreateInstance(property.PropertyType))) continue;
                writer.WritePropertyName(key);
                JsonSerializer.Serialize(writer, field, property.PropertyType, options);
            }
            foreach (DictionaryEntry field in (IDictionary)Extra.GetValue(value)!)
            {
                var key = (string)field.Key;
                if (Fields.ContainsKey(key)) throw new JsonException($"Extra slot shadows fixed field {key}");
                writer.WritePropertyName(key);
                JsonSerializer.Serialize(writer, field.Value, ValueType, options);
            }
            writer.WriteEndObject();
        }
    }
}
