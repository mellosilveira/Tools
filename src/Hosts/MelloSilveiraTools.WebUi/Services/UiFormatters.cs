using System.Text.Json;

namespace MelloSilveiraTools.WebUi.Services;

/// <summary>
/// Stateless display formatting helpers shared across WebUi components.
/// </summary>
public static class UiFormatters
{
    private static readonly JsonSerializerOptions _prettyJson = new() { WriteIndented = true };

    /// <summary>Formats a byte count into a human-readable B / KB / MB string.</summary>
    public static string FormatBytes(long bytes) => bytes switch
    {
        >= 1024L * 1024L => $"{bytes / (1024.0 * 1024.0):F2} MB",
        >= 1024L => $"{bytes / 1024.0:F1} KB",
        _ => $"{bytes} B"
    };

    /// <summary>Returns the trimmed value or a dash placeholder when null or whitespace.</summary>
    public static string DisplayOrDash(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "-" : value;

    /// <summary>Formats a <see cref="JsonElement"/> as indented JSON, or <c>{}</c> when undefined.</summary>
    public static string FormatJson(JsonElement element) =>
        element.ValueKind == JsonValueKind.Undefined ? "{}" : JsonSerializer.Serialize(element, _prettyJson);
}
