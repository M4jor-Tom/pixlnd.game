using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
using System.Text;
using Pixlnd.Domain.Generated;

namespace Pixlnd.Domain;

public sealed class DomainAdmissionException : Exception
{
    public IReadOnlyList<string> Errors { get; }
    public DomainAdmissionException(IEnumerable<string> errors) : this(errors.ToArray()) { }
    private DomainAdmissionException(string[] errors) : base("Domain admission failed:\n" + string.Join("\n", errors))
        => Errors = Array.AsReadOnly(errors);
}

/// <summary>Whole-catalog admission. No usable catalog is returned when any source fails.</summary>
public sealed class Catalog
{
    private readonly Dictionary<string, object> models;
    private readonly Dictionary<string, HashSet<string>> referenceIds;
    private readonly JsonSerializerOptions options = DomainJson.CreateOptions();
    public IReadOnlyCollection<string> SourceNames => models.Keys;
    public GeneratorsSource Generators => Get<GeneratorsSource>("generators");
    public string DataHash { get; }
    private Catalog(Dictionary<string, object> models, Dictionary<string, HashSet<string>> referenceIds, IReadOnlyDictionary<string, string> sources)
    {
        (this.models, this.referenceIds) = (models, referenceIds);
        var hashes = new JsonObject(sources.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => KeyValuePair.Create<string, JsonNode?>(p.Key,
            JsonValue.Create(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Validation.Canonical(DomainJson.ParseObject(p.Value)))))))));
        DataHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(DomainModel.Manifest.ToJsonString() + hashes.ToJsonString()))).ToLowerInvariant();
    }

    public static Catalog LoadDirectory(string directory) => LoadSources(Directory.EnumerateFiles(directory, "*.json")
        .ToDictionary(p => Path.GetFileNameWithoutExtension(p), File.ReadAllText, StringComparer.Ordinal));

    public static Catalog LoadSources(IReadOnlyDictionary<string, string> sources)
    {
        var errors = new List<string>();
        var bound = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        var models = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var name in DomainModel.Sources.Select(p => p.Key).Except(sources.Keys, StringComparer.Ordinal))
            errors.Add($"{name}: required source catalog missing");
        foreach (var (name, json) in sources)
        {
            try
            {
                var raw = DomainJson.ParseObject(json);
                var model = SourceBinding.Bind(name, raw);
                if (!DomainJson.Equivalent(SourceBinding.Unbind(name, model), raw))
                    errors.Add($"{name}: source binding is not reversible");
                bound[name] = model;
            }
            catch (JsonException error) { errors.Add($"{name}: {error.Message}"); }
        }
        var referenceIds = ReferenceIds(bound);
        var validation = new Validation(referenceIds);
        var options = DomainJson.CreateOptions();
        foreach (var (name, model) in bound)
        {
            var owner = SourceBinding.Root(name);
            var sourceErrors = validation.Check(owner, model, name);
            errors.AddRange(sourceErrors);
            if (sourceErrors.Count != 0) continue;
            try
            {
                var type = DomainModel.Type(owner);
                var typed = JsonSerializer.Deserialize(model, type, options) ?? throw new JsonException("Null generated root");
                var generated = JsonSerializer.SerializeToNode(typed, type, options)!.AsObject();
                if (!DomainJson.Equivalent(generated, model)) errors.Add($"{name}: generated model lost bound data");
                else if (!DomainJson.Equivalent(SourceBinding.Unbind(name, generated), DomainJson.ParseObject(sources[name])))
                    errors.Add($"{name}: generated source roundtrip lost data");
                models[name] = typed;
            }
            catch (JsonException error) { errors.Add($"{name}: generated model: {error.Message}"); }
        }
        SemanticValidation.Catalog(bound, errors);
        if (errors.Count != 0) throw new DomainAdmissionException(errors);
        return new Catalog(models, referenceIds, sources);
    }

    /// <summary>A fresh typed copy; callers cannot mutate the admitted catalog's authoritative input.</summary>
    public T Get<T>(string source) where T : class
    {
        if (!models.TryGetValue(source, out var model) || model.GetType() != typeof(T))
            throw new ArgumentException($"{source} does not bind to {typeof(T).Name}", nameof(source));
        return JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(model, options), options)!;
    }

    public JsonObject ExportSource(string source)
    {
        if (!models.TryGetValue(source, out var model)) throw new ArgumentException("Unknown source", nameof(source));
        return SourceBinding.Unbind(source, JsonSerializer.SerializeToNode(model, model.GetType(), options)!.AsObject());
    }

    public T ReadBound<T>(string owner, string json) where T : class
    {
        if (DomainModel.Type(owner) != typeof(T)) throw new ArgumentException("Generated type does not match schema class", nameof(owner));
        var bound = DomainJson.ParseObject(json);
        var errors = ContextReferences.Validator(referenceIds, owner, bound).Check(owner, bound).ToList();
        if (errors.Count != 0) throw new DomainAdmissionException(errors);
        var model = JsonSerializer.Deserialize<T>(bound, options) ?? throw new JsonException("Null generated root");
        errors.AddRange(BoundaryValidation.Check(this, model));
        if (errors.Count != 0) throw new DomainAdmissionException(errors);
        return model;
    }

    public IReadOnlyList<string> ValidateBound<T>(string owner, T model) where T : class
    {
        if (DomainModel.Type(owner) != typeof(T)) throw new ArgumentException("Generated type does not match schema class", nameof(owner));
        var bound = JsonSerializer.SerializeToNode(model, options);
        if (bound is null) return [$"{owner}: required root is null"];
        var errors = ContextReferences.Validator(referenceIds, owner, bound).Check(owner, bound).ToList();
        if (errors.Count == 0) errors.AddRange(BoundaryValidation.Check(this, model));
        return errors;
    }

    private static Dictionary<string, HashSet<string>> ReferenceIds(Dictionary<string, JsonObject> bound)
    {
        var result = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        static JsonNode? At(JsonNode? node, JsonArray path)
        {
            foreach (var key in path) node = node is JsonObject obj ? obj[key!.GetValue<string>()] : null;
            return node;
        }
        foreach (var (owner, definitions) in DomainModel.Manifest["referenceCatalogs"]!.AsObject())
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var definition in definitions!.AsArray())
            {
                var rows = At(bound.GetValueOrDefault(definition.Text("source")), definition!["path"]!.AsArray());
                if (rows is not JsonArray list) continue;
                foreach (var row in list)
                    if (At(row, definition["idPath"]!.AsArray()) is JsonValue value && value.TryGetValue<string>(out var id)) ids.Add(id);
            }
            result[owner] = ids;
        }
        foreach (var (owner, enumeration) in DomainModel.Manifest["referenceEnums"]!.AsObject())
            result.TryAdd(owner, DomainModel.Enums[enumeration!.GetValue<string>()]!["values"]!.AsObject().Select(p => p.Key).ToHashSet(StringComparer.Ordinal));
        return result;
    }
}
