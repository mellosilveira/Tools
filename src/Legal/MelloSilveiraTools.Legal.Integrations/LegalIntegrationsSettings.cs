namespace MelloSilveiraTools.Legal.Integrations;

/// <summary>
/// Configuration settings for external legal integrations (DataJud, DJEN, and fallback AI providers).
/// </summary>
public sealed record LegalIntegrationsSettings
{
    /// <summary>
    /// Enables deterministic mock integration implementations for local development and testing.
    /// Defaults to <see langword="false"/>.
    /// </summary>
    public bool UseMockIntegrations { get; init; }

    /// <summary>
    /// Optional fallback API key used when a tenant has not configured its own BYOK AI provider credential.
    /// </summary>
    public string? FallbackAiApiKey { get; init; }

    /// <summary>
    /// Optional fallback DataJud API key used when a tenant has not configured its own DataJud credential.
    /// </summary>
    public string? FallbackDatajudApiKey { get; init; }

    /// <summary>
    /// Optional override base URL for the DataJud API.
    /// </summary>
    public string? DatajudBaseUrl { get; init; }

    /// <summary>
    /// Optional override base URL for the official DJEN communications API.
    /// </summary>
    public string? DjenBaseUrl { get; init; }
}
