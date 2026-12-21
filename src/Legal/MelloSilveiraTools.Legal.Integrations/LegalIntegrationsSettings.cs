using MelloSilveiraTools.Core.ResiliencePipelines;

namespace MelloSilveiraTools.Legal.Integrations;

/// <summary>
/// Configuration settings for external legal integrations (DataJud, DJEN, BrasilAPI, BCB, and AI providers).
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

    /// <summary>
    /// Optional override base URL for the BrasilAPI service.
    /// </summary>
    public string? BrasilApiBaseUrl { get; init; }

    /// <summary>
    /// Optional override base URL for the Banco Central do Brasil SGS API.
    /// </summary>
    public string? BcbBaseUrl { get; init; }

    /// <summary>
    /// Optional override base URL for the OpenAI API.
    /// </summary>
    public string? OpenAiBaseUrl { get; init; }

    /// <summary>
    /// Optional override base URL for the Groq OpenAI-compatible API.
    /// </summary>
    public string? GroqBaseUrl { get; init; }

    /// <summary>
    /// Optional override base URL for the OpenRouter OpenAI-compatible API.
    /// </summary>
    public string? OpenRouterBaseUrl { get; init; }

    /// <summary>
    /// Optional override base URL for the Google Gemini API.
    /// </summary>
    public string? GeminiBaseUrl { get; init; }

    /// <summary>
    /// Optional override base URL for the Anthropic Messages API.
    /// </summary>
    public string? AnthropicBaseUrl { get; init; }

    /// <summary>
    /// Optional master encryption key used by <c>ILegalSecretProtector</c> to derive the AES-256-GCM key via HKDF.
    /// When omitted, the DI registration falls back to <c>JwtSettings.EncryptionKey</c> if registered.
    /// </summary>
    public string? EncryptionKey { get; init; }

    /// <summary>
    /// Optional HTTP timeout override in seconds for public legal APIs (DataJud, DJEN, BrasilAPI, BCB).
    /// </summary>
    public int? HttpTimeoutSeconds { get; init; }

    /// <summary>
    /// Optional cache TTL in minutes for Banco Central SGS index series entries.
    /// </summary>
    public int? BcbCacheTtlMinutes { get; init; }

    /// <summary>
    /// Enables the periodic background worker that synchronizes monitored OABs with the DJEN API.
    /// Defaults to <see langword="false"/>.
    /// </summary>
    public bool EnableDjenBackgroundSync { get; init; }

    /// <summary>
    /// Optional polling interval in minutes for <c>DjenSyncBackgroundService</c>. Must be greater than zero when enabled.
    /// </summary>
    public int? DjenSyncIntervalMinutes { get; init; }

    /// <summary>
    /// Optional Polly v8 resilience pipeline settings dedicated to outbound legal HTTP integrations.
    /// </summary>
    public ResiliencePipelineSettings? ResiliencePipeline { get; init; }

    /// <summary>
    /// Optional banking, reconciliation, Stone, and Pagar.me V5 integration settings.
    /// </summary>
    public Banking.BankingSettings? Banking { get; init; }
}
