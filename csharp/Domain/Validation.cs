using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Pixlnd.Domain;

/// <summary>Located wire constraints, boolean branches and class predicates from the generated manifest.</summary>
public sealed class Validation
{
    private readonly IReadOnlyDictionary<string, HashSet<string>> references;
    public Validation(IReadOnlyDictionary<string, HashSet<string>>? references = null)
        => this.references = references ?? new Dictionary<string, HashSet<string>>();

    public IReadOnlyList<string> Check(string owner, JsonNode? value, string? path = null)
    {
        var errors = new List<string>();
        Class(owner, value, path ?? owner, errors);
        return errors;
    }

    private void Class(string owner, JsonNode? value, string path, List<string> errors)
    {
        if (value is not JsonObject obj) { errors.Add($"{path}: expected {owner} object"); return; }
        var slots = DomainModel.Slots(owner).ToDictionary(s => s.Text("jsonName"), StringComparer.Ordinal);
        foreach (var key in obj.Select(p => p.Key).Where(k => !slots.ContainsKey(k)))
        {
            if (DomainModel.Class(owner)["extraSlots"]?["induced"] is JsonObject extra)
                Slot(owner, key, extra, obj[key], $"{path}.{key}", errors);
            else errors.Add($"{path}.{key}: undeclared field in {owner}");
        }
        foreach (var (key, metadata) in slots)
        {
            var slot = metadata["induced"]!.AsObject();
            if (!obj.ContainsKey(key))
            {
                if (slot.Flag("required") || slot.Flag("identifier") || slot.Flag("key") || slot.Text("value_presence") == "PRESENT")
                    errors.Add($"{path}.{key}: required field missing");
                continue;
            }
            Slot(owner, key, slot, obj[key], $"{path}.{key}", errors);
            if (slot["equals_expression"] is not null)
            {
                if (metadata.ContainsKey("expressionLiteral"))
                {
                    if (!JsonNode.DeepEquals(obj[key], metadata["expressionLiteral"])) errors.Add($"{path}.{key}: literal expression mismatch");
                }
                else SemanticValidation.Expression(owner, key, obj, path, errors);
            }
        }
        foreach (var name in new[] { owner }.Concat(DomainModel.Class(owner)["ancestors"]!.AsArray().Select(n => n!.GetValue<string>())))
        {
            var declaration = DomainModel.Class(name)["declaration"]!;
            ClassExpression(owner, declaration, obj, path, errors);
            foreach (var rule in declaration["rules"]?.AsArray() ?? [])
            {
                var pre = new List<string>();
                if (rule!["preconditions"] is JsonNode condition) ClassExpression(owner, condition, obj, path, pre, predicate: true);
                var branch = pre.Count == 0 ? "postconditions" : "elseconditions";
                if (rule[branch] is JsonNode post) ClassExpression(owner, post, obj, path, errors);
            }
        }
    }

    private void ClassExpression(string owner, JsonNode expression, JsonObject obj, string path, List<string> errors, bool predicate = false)
    {
        if (expression["slot_conditions"] is JsonObject conditions)
            foreach (var (name, condition) in conditions)
            {
                var metadata = DomainModel.Slots(owner).FirstOrDefault(s => s["induced"].Text("name") == name || s.Text("jsonName") == name);
                var key = metadata?.Text("jsonName") ?? condition.Text("alias");
                if (key.Length == 0) key = name;
                if (obj.ContainsKey(key))
                {
                    Slot(owner, key, condition!.AsObject(), obj[key], $"{path}.{key}", errors);
                    if (condition!["equals_expression"] is not null && condition.Text("equals_expression") is not ("True" or "False"))
                        SemanticValidation.Condition(owner, key, condition.Text("equals_expression"), obj, path, errors);
                }
                else if (condition.Flag("required") || condition.Text("value_presence") == "PRESENT" || predicate && condition.Text("value_presence") != "ABSENT")
                    errors.Add($"{path}.{key}: condition requires field");
            }
        Boolean(expression, branch => ClassExpression(owner, branch, obj, path, errors, predicate),
            branch => { var found = new List<string>(); ClassExpression(owner, branch, obj, path, found, predicate); return found.Count == 0; }, path, errors);
    }

    private void Slot(string owner, string key, JsonObject slot, JsonNode? value, string path, List<string> errors)
    {
        if (slot.Text("value_presence") == "ABSENT") { errors.Add($"{path}: field must be absent"); return; }
        if (value is null)
        {
            if (slot.Flag("required") || slot.Flag("key") || slot.Flag("identifier")) errors.Add($"{path}: required value is null");
            return;
        }
        if (slot["array"] is JsonObject array)
        {
            Array(owner, key, slot, array["dimensions"]!.AsArray(), value, path, 0, errors);
            return;
        }
        if (slot.Flag("multivalued"))
        {
            var range = slot.Text("range");
            bool keyed = slot.Flag("inlined") && !slot.Flag("inlined_as_list") && DomainModel.Classes.ContainsKey(range)
                && DomainModel.Slots(range).Any(s => s["induced"].Flag("identifier") || s["induced"].Flag("key"));
            var values = value is JsonArray list && !keyed ? list.Select((v, i) => (i.ToString(CultureInfo.InvariantCulture), v)).ToArray()
                : value is JsonObject map && keyed ? map.Select(p => (p.Key, p.Value)).ToArray() : null;
            if (values is null) { errors.Add($"{path}: expected {(keyed ? "keyed object" : "list")}"); return; }
            Cardinality(slot, values.Length, path, errors);
            var scalar = slot.DeepClone().AsObject();
            scalar.Remove("multivalued"); scalar.Remove("has_member"); scalar.Remove("all_members");
            foreach (var (index, item) in values)
            {
                JsonNode? checkedItem = item;
                if (keyed && item is JsonObject implicitRow)
                {
                    checkedItem = implicitRow.DeepClone();
                    foreach (var id in DomainModel.Slots(range).Where(s => s["induced"].Flag("key") || s["induced"].Flag("identifier")))
                        if (!checkedItem.AsObject().ContainsKey(id.Text("jsonName"))) checkedItem[id.Text("jsonName")] = index;
                }
                Slot(owner, key, scalar, checkedItem, $"{path}[{index}]", errors);
                if (keyed && item is JsonObject row)
                    foreach (var id in DomainModel.Slots(range).Where(s => s["induced"].Flag("key") || s["induced"].Flag("identifier")))
                        if (row.ContainsKey(id.Text("jsonName")) && row[id.Text("jsonName")]?.ToString() != index) errors.Add($"{path}[{index}]: key/body mismatch");
            }
            if (slot.Flag("list_elements_unique") && values.Select(v => Canonical(v.Item2)).Distinct().Count() != values.Length)
                errors.Add($"{path}: duplicate collection member");
            Members(owner, key, slot, values.Select(v => v.Item2), path, errors);
            if (DomainModel.Classes.ContainsKey(range)) UniqueKeys(range, values.Select(v => v.Item2), path, errors);
            return;
        }
        bool union = slot["any_of"] is JsonArray || slot["exactly_one_of"] is JsonArray;
        if (!union && slot.Text("range").Length > 0) Range(owner, key, slot, value, path, errors);
        Boolean(slot, branch => Slot(owner, key, branch.AsObject(), value, path, errors),
            branch => { var found = new List<string>(); Slot(owner, key, branch.AsObject(), value, path, found); return found.Count == 0; }, path, errors);
        if (slot["range_expression"] is JsonNode expr && value is JsonObject obj)
            ClassExpression(slot.Text("range"), expr, obj, path, errors);
        ScalarConstraints(slot, value, path, errors);
    }

    private static void Boolean(JsonNode expression, Action<JsonNode> apply, Func<JsonNode, bool> matches, string path, List<string> errors)
    {
        foreach (var mode in new[] { "any_of", "exactly_one_of", "none_of", "all_of" })
        {
            if (expression[mode] is not JsonArray branches) continue;
            if (mode == "all_of") { foreach (var branch in branches) apply(branch!); continue; }
            int count = branches.Count(branch => matches(branch!));
            if (mode == "any_of" && count == 0 || mode == "exactly_one_of" && count != 1 || mode == "none_of" && count != 0)
                errors.Add($"{path}: {mode} branch constraint failed ({count} matched)");
        }
    }

    private void Range(string owner, string key, JsonNode slot, JsonNode value, string path, List<string> errors)
    {
        var range = slot.Text("range");
        if (DomainModel.Classes.ContainsKey(range))
        {
            bool inline = slot.Flag("inlined") || slot.Flag("inlined_as_list") || !DomainModel.Slots(range).Any(s => s["induced"].Flag("identifier") || s["induced"].Flag("key"));
            if (inline)
            {
                var candidates = new List<string>();
                Class(range, value, path, candidates);
                if (candidates.Count == 0) return;
                foreach (var (name, definition) in DomainModel.Classes)
                {
                    if (!definition!["ancestors"]!.AsArray().Any(a => a!.GetValue<string>() == range)) continue;
                    var found = new List<string>(); Class(name, value, path, found);
                    if (found.Count == 0) return;
                }
                errors.AddRange(candidates);
                return;
            }
            if (value.GetValueKind() != JsonValueKind.String) { errors.Add($"{path}: expected reference ID"); return; }
            if (!references.TryGetValue(range, out var ids)) errors.Add($"{path}: no reference context for {range}; admission refused");
            else if (!ids.Contains(value.GetValue<string>()) && !Sentinel(owner, key, value.GetValue<string>()))
                errors.Add($"{path}: unknown {range} {value}");
            return;
        }
        if (DomainModel.Enums[range] is JsonNode enumeration)
        {
            if (value.GetValueKind() != JsonValueKind.String || enumeration["values"]?[value.ToString()] is null)
                errors.Add($"{path}: unknown {range} enum label {value}");
            return;
        }
        if (DomainModel.Manifest["types"]?[range] is not JsonNode type) { errors.Add($"{path}: unknown range {range}"); return; }
        var declaration = type["declaration"]!;
        if (declaration.Text("typeof").Length > 0)
        {
            Range(owner, key, new JsonObject { ["range"] = declaration.Text("typeof") }, value, path, errors);
            ScalarConstraints(declaration, value, path, errors);
            return;
        }
        var uri = declaration.Text("uri");
        bool ok = uri switch
        {
            "xsd:integer" => value.GetValueKind() == JsonValueKind.Number && BigInteger.TryParse(value.ToJsonString(), out _),
            "xsd:float" or "xsd:double" or "xsd:decimal" => value.GetValueKind() == JsonValueKind.Number
                && double.TryParse(value.ToJsonString(), CultureInfo.InvariantCulture, out var number) && double.IsFinite(number),
            "xsd:boolean" => value.GetValueKind() is JsonValueKind.True or JsonValueKind.False,
            _ => value.GetValueKind() == JsonValueKind.String,
        };
        if (!ok) errors.Add($"{path}: expected {range} ({uri})");
        ScalarConstraints(declaration, value, path, errors);
    }

    private static bool Sentinel(string owner, string key, string value) => DomainModel.Manifest["referenceSentinels"]!.AsArray()
        .Any(s => s.Text("class") == owner && s.Text("slot") == key && s!["values"]!.AsArray().Any(v => v!.GetValue<string>() == value));

    private void Members(string owner, string key, JsonNode slot, IEnumerable<JsonNode?> values, string path, List<string> errors)
    {
        JsonObject Member(JsonObject condition)
        {
            var member = condition.DeepClone().AsObject();
            if (!member.ContainsKey("range") && slot["range"] is JsonNode range) member["range"] = range.DeepClone();
            if (!member.ContainsKey("inlined") && slot["inlined"] is JsonNode inline) member["inlined"] = inline.DeepClone();
            return member;
        }
        if (slot["has_member"] is JsonObject has && !values.Any(v => { var e = new List<string>(); Slot(owner, key, Member(has), v, path, e); return e.Count == 0; }))
            errors.Add($"{path}: required member missing");
        if (slot["all_members"] is JsonObject all)
            foreach (var value in values) Slot(owner, key, Member(all), value, path, errors);
    }

    private void Array(string owner, string key, JsonObject slot, JsonArray dimensions, JsonNode value, string path, int depth, List<string> errors)
    {
        if (value is not JsonArray rows) { errors.Add($"{path}: expected array dimension {depth}"); return; }
        Cardinality(dimensions[depth]!, rows.Count, path, errors);
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i] is not JsonNode item) { errors.Add($"{path}[{i}]: null array element"); continue; }
            if (depth + 1 < dimensions.Count) Array(owner, key, slot, dimensions, item, $"{path}[{i}]", depth + 1, errors);
            else { var scalar = slot.DeepClone().AsObject(); scalar.Remove("array"); Slot(owner, key, scalar, item, $"{path}[{i}]", errors); }
        }
    }

    private static void UniqueKeys(string range, IEnumerable<JsonNode?> values, string path, List<string> errors)
    {
        if (DomainModel.Class(range)["declaration"]?["unique_keys"] is not JsonObject keys) return;
        foreach (var (name, definition) in keys)
        {
            var fields = definition!["unique_key_slots"]!.AsArray().Select(s => s!.GetValue<string>())
                .Select(s => DomainModel.Slots(range).FirstOrDefault(m => m["induced"].Text("name") == s || m.Text("jsonName") == s)?.Text("jsonName") ?? s).ToArray();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in values.OfType<JsonObject>())
                if (fields.All(row.ContainsKey) && !seen.Add(Canonical(new JsonArray(fields.Select(f => row[f]?.DeepClone()).ToArray()))))
                    errors.Add($"{path}: duplicate compound key {name}");
        }
    }

    private static void Cardinality(JsonNode slot, int count, string path, List<string> errors)
    {
        if (slot["minimum_cardinality"] is JsonNode min && count < int.Parse(min.ToString(), CultureInfo.InvariantCulture)
            || slot["maximum_cardinality"] is JsonNode max && count > int.Parse(max.ToString(), CultureInfo.InvariantCulture)
            || slot["exact_cardinality"] is JsonNode exact && count != int.Parse(exact.ToString(), CultureInfo.InvariantCulture))
            errors.Add($"{path}: invalid cardinality {count}");
    }

    private static void ScalarConstraints(JsonNode slot, JsonNode value, string path, List<string> errors)
    {
        if (slot.Text("equals_expression") is "True" or "False")
        {
            bool expected = slot.Text("equals_expression") == "True";
            if (value.GetValueKind() != (expected ? JsonValueKind.True : JsonValueKind.False)) errors.Add($"{path}: expected boolean literal {expected}");
        }
        if (slot["equals_string"] is JsonNode text && (value.GetValueKind() != JsonValueKind.String || value.ToString() != text.ToString())) errors.Add($"{path}: expected literal {text}");
        if (slot["equals_string_in"] is JsonArray labels && !labels.Any(label => JsonNode.DeepEquals(label, value))) errors.Add($"{path}: not a declared literal");
        if (slot["pattern"] is JsonNode pattern && (value.GetValueKind() != JsonValueKind.String || !Regex.IsMatch(value.ToString(), pattern.ToString(), RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)))) errors.Add($"{path}: pattern mismatch");
        foreach (var name in new[] { "minimum_value", "maximum_value", "equals_number" })
        {
            if (slot[name] is not JsonNode bound) continue;
            if (value.GetValueKind() != JsonValueKind.Number) { errors.Add($"{path}: {name} requires a number"); continue; }
            int compare = CompareNumbers(value, bound);
            if (name == "minimum_value" && compare < 0 || name == "maximum_value" && compare > 0 || name == "equals_number" && compare != 0) errors.Add($"{path}: {name} {bound} violated");
        }
    }

    internal static int CompareNumbers(JsonNode left, JsonNode right)
    {
        static (int Sign, string Digits, BigInteger Exponent) Parts(JsonNode node)
        {
            var text = node.ToJsonString();
            int sign = text.StartsWith('-') ? -1 : 1;
            var parts = text.TrimStart('-').Split(['e', 'E']);
            var decimalParts = parts[0].Split('.');
            var digits = string.Join("", decimalParts).TrimStart('0');
            var exponent = (parts.Length == 2 ? BigInteger.Parse(parts[1], CultureInfo.InvariantCulture) : BigInteger.Zero)
                - (decimalParts.Length == 2 ? decimalParts[1].Length : 0) + digits.Length;
            return (digits.Length == 0 ? 0 : sign, digits, exponent);
        }
        var a = Parts(left); var b = Parts(right);
        if (a.Sign != b.Sign) return a.Sign.CompareTo(b.Sign);
        if (a.Sign == 0) return 0;
        int magnitude = a.Exponent.CompareTo(b.Exponent);
        if (magnitude == 0)
        {
            int length = Math.Max(a.Digits.Length, b.Digits.Length);
            magnitude = string.CompareOrdinal(a.Digits.PadRight(length, '0'), b.Digits.PadRight(length, '0'));
        }
        return a.Sign * magnitude;
    }

    internal static string Canonical(JsonNode? node) => node switch
    {
        JsonObject obj => "{" + string.Join(",", obj.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => JsonSerializer.Serialize(p.Key) + ":" + Canonical(p.Value))) + "}",
        JsonArray list => "[" + string.Join(",", list.Select(Canonical)) + "]",
        _ => node?.ToJsonString() ?? "null",
    };
}
