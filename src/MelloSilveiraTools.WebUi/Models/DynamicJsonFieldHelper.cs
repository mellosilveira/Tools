using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MelloSilveiraTools.WebUi.Models;

/// <summary>
/// Stateless helper utilities for converting polymorphic JSON payloads into dynamic UI fields
/// while preserving optional <c>$type</c> discriminators and invariant numeric formatting.
/// </summary>
public static class DynamicJsonFieldHelper
{
    private static readonly JsonSerializerOptions CompactJsonOptions = new() { WriteIndented = false };
    private static readonly JsonSerializerOptions PrettyJsonOptions = new() { WriteIndented = true };

    /// <summary>
    /// Clones a <see cref="JsonElement"/> into a mutable <see cref="JsonObject"/>,
    /// returning an empty object if <paramref name="element"/> is undefined or not a JSON object.
    /// </summary>
    /// <param name="element">Source JSON element.</param>
    /// <param name="defaultDiscriminator">Optional <c>$type</c> discriminator applied when absent.</param>
    /// <returns>Mutable <see cref="JsonObject"/> ready for dynamic form binding.</returns>
    public static JsonObject CreateMutableObject(JsonElement element, string? defaultDiscriminator = null)
    {
        JsonObject? parsed = element.ValueKind == JsonValueKind.Object
            ? JsonNode.Parse(element.GetRawText()) as JsonObject
            : null;

        return NormalizeObjectWithDiscriminator(parsed ?? [], defaultDiscriminator);
    }

    /// <summary>
    /// Parses raw JSON text into a mutable <see cref="JsonObject"/> and ensures <c>$type</c> when specified.
    /// </summary>
    /// <param name="rawJson">Raw JSON object string.</param>
    /// <param name="defaultDiscriminator">Optional <c>$type</c> discriminator applied when absent.</param>
    /// <returns>Mutable <see cref="JsonObject"/>.</returns>
    public static JsonObject ParseMutableObject(string? rawJson, string? defaultDiscriminator = null)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
            return NormalizeObjectWithDiscriminator([], defaultDiscriminator);

        JsonNode? parsed = JsonNode.Parse(rawJson);
        JsonObject? source = parsed as JsonObject;
        return NormalizeObjectWithDiscriminator(source ?? [], defaultDiscriminator);
    }

    /// <summary>
    /// Ensures the <c>$type</c> discriminator (if present or supplied via <paramref name="defaultDiscriminator"/>)
    /// appears first in a cloned <see cref="JsonObject"/> and returns serialized <see cref="JsonElement"/> output.
    /// </summary>
    /// <param name="source">Source mutable object.</param>
    /// <param name="defaultDiscriminator">Fallback discriminator when <paramref name="source"/> omits <c>$type</c>.</param>
    /// <returns>Cloned <see cref="JsonElement"/> suitable for API request DTOs.</returns>
    public static JsonElement ToJsonElement(JsonObject source, string? defaultDiscriminator = null)
    {
        ArgumentNullException.ThrowIfNull(source);

        JsonObject normalized = NormalizeObjectWithDiscriminator(source, defaultDiscriminator);
        string raw = normalized.ToJsonString(CompactJsonOptions);
        using JsonDocument doc = JsonDocument.Parse(raw);
        return doc.RootElement.Clone();
    }

    /// <summary>
    /// Formats a <see cref="JsonObject"/> as indented JSON, ensuring <c>$type</c> when <paramref name="defaultDiscriminator"/> is given.
    /// </summary>
    /// <param name="source">Source mutable object.</param>
    /// <param name="defaultDiscriminator">Optional fallback discriminator.</param>
    /// <returns>Indented JSON string.</returns>
    public static string ToPrettyJsonString(JsonObject source, string? defaultDiscriminator = null)
    {
        ArgumentNullException.ThrowIfNull(source);

        JsonObject normalized = NormalizeObjectWithDiscriminator(source, defaultDiscriminator);
        return normalized.ToJsonString(PrettyJsonOptions);
    }

    /// <summary>
    /// Extracts top-level properties present across every JSON object in <paramref name="elements"/>
    /// (excluding <c>$type</c>) into a shared <c>Commons</c> object and returns per-item objects retaining only
    /// model-specific properties.
    /// </summary>
    /// <param name="elements">Sequence of JSON object elements (e.g., all registered models).</param>
    /// <returns>
    /// A tuple containing the shared <c>Commons</c> <see cref="JsonObject"/> and the corresponding
    /// per-element specific <see cref="JsonObject"/> instances.
    /// </returns>
    public static (JsonObject Commons, List<JsonObject> Specifics) SplitCommonFields(IReadOnlyList<JsonElement> elements)
    {
        ArgumentNullException.ThrowIfNull(elements);

        List<JsonObject> parsed = [.. elements.Select(static e => CreateMutableObject(e))];
        if (parsed.Count < 2)
            return ([], parsed);

        HashSet<string> commonKeys = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, JsonNode?> kv in parsed[0])
        {
            if (string.Equals(kv.Key, "$type", StringComparison.Ordinal))
                continue;

            bool presentInAll = parsed.All(obj => obj.ContainsKey(kv.Key));
            if (presentInAll)
                commonKeys.Add(kv.Key);
        }

        if (commonKeys.Count == 0)
            return ([], parsed);

        JsonObject commons = [];
        foreach (KeyValuePair<string, JsonNode?> kv in parsed[0])
        {
            if (commonKeys.Contains(kv.Key))
                commons[kv.Key] = kv.Value?.DeepClone();
        }

        List<JsonObject> specifics = new(parsed.Count);
        foreach (JsonObject item in parsed)
        {
            JsonObject specific = [];
            foreach (KeyValuePair<string, JsonNode?> kv in item)
            {
                if (string.Equals(kv.Key, "$type", StringComparison.Ordinal) || commonKeys.Contains(kv.Key))
                    continue;

                specific[kv.Key] = kv.Value?.DeepClone();
            }

            specifics.Add(specific);
        }

        return (commons, specifics);
    }

    /// <summary>
    /// Extracts the <c>$type</c> discriminator from <paramref name="source"/> when present, otherwise <paramref name="fallback"/>.
    /// </summary>
    /// <param name="source">JSON object node.</param>
    /// <param name="fallback">Optional fallback discriminator.</param>
    /// <returns>Resolved discriminator or <see langword="null"/>.</returns>
    public static string? ExtractDiscriminator(JsonObject source, string? fallback = null)
    {
        ArgumentNullException.ThrowIfNull(source);

        bool hasType = source.TryGetPropertyValue("$type", out JsonNode? existing);
        if (hasType && existing is JsonValue typeVal && typeVal.TryGetValue(out string? str) && !string.IsNullOrWhiteSpace(str))
            return str;

        return string.IsNullOrWhiteSpace(fallback) ? null : fallback;
    }

    /// <summary>
    /// Converts a camelCase or PascalCase JSON property key into a readable field label (e.g., <c>youngModulus</c> → <c>Young Modulus</c>).
    /// </summary>
    /// <param name="propertyName">Raw JSON property name.</param>
    /// <returns>Spaced, capitalized label.</returns>
    public static string FormatLabel(string propertyName)
    {
        if (string.IsNullOrWhiteSpace(propertyName))
            return string.Empty;

        StringBuilder sb = new(propertyName.Length + 6);
        for (int i = 0; i < propertyName.Length; i++)
        {
            char c = propertyName[i];
            if (c is '_' or '-')
            {
                if (sb.Length > 0 && sb[^1] != ' ')
                    sb.Append(' ');
                continue;
            }

            if (i == 0)
            {
                sb.Append(char.ToUpperInvariant(c));
                continue;
            }

            char prev = propertyName[i - 1];
            bool prevLowerOrDigit = char.IsLower(prev) || char.IsDigit(prev);
            if (char.IsUpper(c) && prevLowerOrDigit && sb.Length > 0 && sb[^1] != ' ')
                sb.Append(' ');

            sb.Append(c);
        }

        return sb.ToString();
    }

    /// <summary>
    /// Formats a numeric <see cref="JsonValue"/> using <see cref="CultureInfo.InvariantCulture"/>.
    /// </summary>
    /// <param name="value">JSON scalar value.</param>
    /// <returns>Invariant numeric string representation.</returns>
    public static string FormatNumberValue(JsonValue value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value.TryGetValue(out double d))
            return d.ToString("G15", CultureInfo.InvariantCulture);

        if (value.TryGetValue(out decimal dec))
            return dec.ToString(CultureInfo.InvariantCulture);

        if (value.TryGetValue(out long l))
            return l.ToString(CultureInfo.InvariantCulture);

        if (value.TryGetValue(out int i))
            return i.ToString(CultureInfo.InvariantCulture);

        return value.ToString();
    }

    /// <summary>
    /// Formats a read-only scalar <see cref="JsonNode"/> for compact field display.
    /// </summary>
    /// <param name="node">JSON scalar or null node.</param>
    /// <returns>Display string.</returns>
    public static string FormatScalarDisplay(JsonNode? node)
    {
        if (node is null)
            return "null";

        if (node is JsonValue value)
        {
            return value.GetValueKind() switch
            {
                JsonValueKind.Number => FormatNumberValue(value),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                JsonValueKind.Null => "null",
                _ => value.ToString()
            };
        }

        return node.ToJsonString(CompactJsonOptions);
    }

    /// <summary>
    /// Creates a new default item <see cref="JsonNode"/> matching the shape of existing items in <paramref name="array"/>.
    /// </summary>
    /// <param name="array">Target JSON array.</param>
    /// <returns>A newly created item node.</returns>
    public static JsonNode CreateArrayItemTemplate(JsonArray array)
    {
        ArgumentNullException.ThrowIfNull(array);

        if (array.Count == 0)
            return JsonValue.Create(0.0)!;

        JsonNode? sample = array[^1];
        if (sample is null)
            return JsonValue.Create(0.0)!;

        if (sample is JsonObject sampleObj)
        {
            JsonObject copy = [];
            foreach (KeyValuePair<string, JsonNode?> kv in sampleObj)
                copy[kv.Key] = CloneZeroed(kv.Value);

            return copy;
        }

        return CloneZeroed(sample) ?? JsonValue.Create(0.0)!;
    }

    private static JsonNode? CloneZeroed(JsonNode? node)
    {
        if (node is null)
            return null;

        if (node is JsonObject obj)
        {
            JsonObject copy = [];
            foreach (KeyValuePair<string, JsonNode?> kv in obj)
            {
                copy[kv.Key] = string.Equals(kv.Key, "$type", StringComparison.Ordinal)
                    ? kv.Value?.DeepClone()
                    : CloneZeroed(kv.Value);
            }

            return copy;
        }

        if (node is JsonArray arr)
        {
            JsonArray copy = [];
            foreach (JsonNode? item in arr)
                copy.Add(CloneZeroed(item));

            return copy;
        }

        if (node is JsonValue val)
        {
            return val.GetValueKind() switch
            {
                JsonValueKind.Number => JsonValue.Create(0.0),
                JsonValueKind.True or JsonValueKind.False => JsonValue.Create(false),
                JsonValueKind.String => JsonValue.Create(val.ToString()),
                _ => null
            };
        }

        return node.DeepClone();
    }

    private static JsonObject NormalizeObjectWithDiscriminator(JsonObject source, string? defaultDiscriminator)
    {
        string? discriminator = ExtractDiscriminator(source, defaultDiscriminator);
        JsonObject normalized = [];

        if (!string.IsNullOrWhiteSpace(discriminator))
            normalized["$type"] = discriminator;

        foreach (KeyValuePair<string, JsonNode?> kv in source)
        {
            if (string.Equals(kv.Key, "$type", StringComparison.Ordinal))
                continue;

            normalized[kv.Key] = kv.Value?.DeepClone();
        }

        return normalized;
    }
}
