using System.Reflection;
using System.Runtime.Serialization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Pixlnd.Domain.Serialization;

public sealed class RawEnumJsonConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) => typeToConvert.IsEnum;

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(typeof(RawEnumConverter<>).MakeGenericType(typeToConvert))!;

    private sealed class RawEnumConverter<T> : JsonConverter<T> where T : struct, Enum
    {
        private static readonly Dictionary<string, T> FromWire = typeof(T).GetFields(BindingFlags.Public | BindingFlags.Static)
            .ToDictionary(field => field.GetCustomAttribute<EnumMemberAttribute>()?.Value
                ?? throw new InvalidOperationException($"Missing raw enum label: {typeof(T)}.{field.Name}"),
                field => (T)field.GetValue(null)!, StringComparer.Ordinal);
        private static readonly Dictionary<T, string> ToWire = FromWire.ToDictionary(pair => pair.Value, pair => pair.Key);

        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.String || !FromWire.TryGetValue(reader.GetString()!, out var value))
                throw new JsonException($"Unknown {typeof(T).Name} label.");
            return value;
        }

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        {
            if (!ToWire.TryGetValue(value, out var text))
                throw new JsonException($"Unknown {typeof(T).Name} value.");
            writer.WriteStringValue(text);
        }
    }
}
