using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Entities;

/// <summary>
/// Represents a tenant BYOK AI provider configuration persisted in the <c>ai_provider_configs</c> table.
/// </summary>
[Table("ai_provider_configs")]
public record AiProviderConfigEntity : CompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="AiProviderConfigEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public AiProviderConfigEntity()
    {
        Provider = string.Empty;
        ModelName = string.Empty;
    }

    /// <summary>
    /// Provider identifier (<c>gemini</c>, <c>groq</c>, <c>openrouter</c>, <c>openai</c>, <c>anthropic</c>, or <c>custom_openai_compatible</c>).
    /// </summary>
    [Column]
    public required string Provider { get; init; }

    /// <summary>
    /// Selected model name for this provider.
    /// </summary>
    [Column]
    public required string ModelName { get; init; }

    /// <summary>
    /// Optional encrypted API key ciphertext.
    /// </summary>
    [Column]
    public string? ApiKeyEncrypted { get; init; }

    /// <summary>
    /// Optional last four characters of the configured API key for UI display.
    /// </summary>
    [Column]
    public string? ApiKeyLast4 { get; init; }

    /// <summary>
    /// Optional custom base URL for OpenAI-compatible endpoints.
    /// </summary>
    [Column]
    public string? CustomBaseUrl { get; init; }

    /// <summary>
    /// Maximum confidentiality tier allowed to be transmitted to this provider.
    /// </summary>
    [Column]
    public string MaxAllowedConfidentiality { get; init; } = "confidencial";

    /// <summary>
    /// Indicates whether personally identifiable information should be masked before sending prompts.
    /// </summary>
    [Column]
    public bool MaskPiiBeforeSend { get; init; } = true;

    /// <summary>
    /// Indicates whether this provider configuration is active.
    /// </summary>
    [Column]
    public bool Active { get; init; } = true;

    /// <summary>
    /// UTC timestamp of the last update.
    /// </summary>
    [Column]
    public DateTimeOffset UpdatedAt { get; init; }

    /// <summary>
    /// Optional identifier of the user who last updated this configuration.
    /// </summary>
    [Column]
    public long? UpdatedByUserId { get; init; }
}
