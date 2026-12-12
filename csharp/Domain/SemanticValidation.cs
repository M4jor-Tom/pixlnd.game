using System.Text.Json;
using System.Text.Json.Nodes;

namespace Pixlnd.Domain;

internal static class SemanticValidation
{
    // These are the approved predicates, not an interpreter for arbitrary formula text.
    internal static void Expression(string owner, string key, JsonObject obj, string path, List<string> errors)
    {
        bool? valid = (owner, key) switch
        {
            ("generators-source", "design") => Compare(obj, "design.defence.dodge.stamina", "design.movement.stamina.max", n => n <= 0),
            ("generator-design", "settlement") => Compare(obj, "settlement.radius", "settlement.blend", n => n > 0),
            ("generator-design", "feel") => Feel(obj["feel"]),
            ("generator-design-creature-roles", "mage") => Compare(obj, "mage.range", "mage.keep-away", n => n > 0),
            ("generator-design-creature-roles", "ranged") => Compare(obj, "ranged.range", "ranged.keep-away", n => n > 0),
            ("generator-design-spawns", "ai") => Ai(obj["ai"]),
            ("item" or "formula", "upgrade-count") => obj["upgrades"] is JsonArray upgrades
                && obj[key]?.ToString() == upgrades.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
            _ => null,
        };
        if (valid is null) errors.Add($"{path}.{key}: semantic expression is not implemented for {owner}; admission refused");
        else if (!valid.Value) errors.Add($"{path}.{key}: semantic predicate failed");
    }

    internal static void Condition(string owner, string key, string expression, JsonObject obj, string path, List<string> errors)
    {
        if (owner == "saved-special" && key == "recovery" && expression == "min({recovery}, {left})")
        {
            if (!Compare(obj, "recovery", "left", n => n <= 0)) errors.Add($"{path}.{key}: recovery exceeds remaining time");
        }
        else errors.Add($"{path}.{key}: unsupported conditional expression; admission refused");
    }

    private static JsonNode? At(JsonNode? obj, string path)
    {
        foreach (var key in path.Split('.')) obj = obj is JsonObject map ? map[key] : null;
        return obj;
    }

    private static bool Compare(JsonNode obj, string left, string right, Func<int, bool> predicate)
    {
        var a = At(obj, left); var b = At(obj, right);
        return a?.GetValueKind() == JsonValueKind.Number && b?.GetValueKind() == JsonValueKind.Number
            && predicate(Validation.CompareNumbers(a, b));
    }

    private static bool Feel(JsonNode? feel)
    {
        if (At(feel, "hit-stop.max-s") is not JsonNode max || max.GetValueKind() != JsonValueKind.Number
            || At(feel, "events") is not JsonObject events) return false;
        return events.All(e => At(e.Value, "hit-stop-s") is JsonNode duration
            && duration.GetValueKind() == JsonValueKind.Number && Validation.CompareNumbers(duration, max) <= 0);
    }

    private static bool Ai(JsonNode? ai)
    {
        if (ai is not JsonObject obj || !double.TryParse(obj["sim-radius"]?.ToString(), System.Globalization.CultureInfo.InvariantCulture, out var sim)
            || !double.TryParse(obj["aggro-range"]?.ToString(), System.Globalization.CultureInfo.InvariantCulture, out var aggro)
            || !double.TryParse(obj["leash"]?.ToString(), System.Globalization.CultureInfo.InvariantCulture, out var leash)) return false;
        return sim >= aggro + leash;
    }

    internal static void Catalog(IReadOnlyDictionary<string, JsonObject> bound, List<string> errors)
    {
        if (bound.TryGetValue("rulesets", out var rulesets) && rulesets["entries"] is JsonArray entries)
        {
            var defaults = entries.OfType<JsonObject>().Where(e => e["value"] is JsonObject row
                && row["default"]?.GetValueKind() == JsonValueKind.True).ToArray();
            if (defaults.Length != 1 || defaults[0]?["key"]?.ToString() != "ruleset-hybrid")
                errors.Add("rulesets.entries: exactly the hybrid default ruleset is required");
        }
        if (!bound.TryGetValue("creatures", out var creatures) || !bound.TryGetValue("pet-food", out var food)) return;
        if (creatures["entries"] is not JsonArray creatureRows || food["foods"] is not JsonObject foods
            || foods["entries"] is not JsonArray foodRows) return;
        var creaturesById = creatureRows.OfType<JsonObject>().GroupBy(r => r["key"]?.ToString() ?? "").ToDictionary(g => g.Key, g => g.First()["value"]);
        var foodById = foodRows.OfType<JsonObject>().GroupBy(r => r["key"]?.ToString() ?? "").ToDictionary(g => g.Key, g => g.First()["value"]);
        foreach (var (id, row) in creaturesById)
        {
            if (row is not JsonObject creature || creature["tame"] is not JsonValue tame || tame.GetValueKind() != JsonValueKind.String) continue;
            var target = tame.ToString();
            if (!foodById.TryGetValue(target, out var definition) || definition is not JsonObject f || f["tames"]?.ToString() != id)
                errors.Add($"creatures.{id}.tame: food reciprocity failed");
        }
        foreach (var (id, row) in foodById)
        {
            if (row is not JsonObject f || f["tames"] is not JsonValue target) continue;
            var creatureId = target.ToString();
            if (!creaturesById.TryGetValue(creatureId, out var c) || c is not JsonObject creature || creature["tame"]?.ToString() != id)
                errors.Add($"pet-food.{id}.tames: creature reciprocity failed for {creatureId}");
            else if (creature["aid"] is JsonNode aid && aid.GetValueKind() == JsonValueKind.Number
                && f["id"] is JsonNode subtype && subtype.GetValueKind() == JsonValueKind.Number
                && Validation.CompareNumbers(aid, subtype) != 0)
                errors.Add($"pet-food.{id}.id: food subtype disagrees with known creature source identity");
        }
    }
}
