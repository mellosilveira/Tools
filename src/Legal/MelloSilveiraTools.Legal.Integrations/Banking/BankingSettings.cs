namespace MelloSilveiraTools.Legal.Integrations.Banking;

/// <summary>
/// Configuration settings for Fase 6 banking synchronization, OFX import, webhook inbox processing,
/// and payment provider integrations (Stone first, provider-agnostic core).
/// </summary>
public sealed record BankingSettings
{
    /// <summary>
    /// Enables deterministic mock banking and payment provider behavior for local development and testing.
    /// Defaults to <see langword="false"/>.
    /// </summary>
    public bool UseMockBanking { get; init; }

    /// <summary>
    /// Enables the periodic background worker that drains pending <c>webhook_events</c> inbox rows.
    /// Defaults to <see langword="false"/>.
    /// </summary>
    public bool EnableWebhookInboxProcessor { get; init; }

    /// <summary>
    /// Optional polling interval in seconds for <c>WebhookInboxProcessorBackgroundService</c>.
    /// Must be greater than zero when enabled.
    /// </summary>
    public int? WebhookInboxIntervalSeconds { get; init; }

    /// <summary>
    /// Enables the periodic background worker that polls active bank accounts as a webhook fallback.
    /// Defaults to <see langword="false"/>.
    /// </summary>
    public bool EnableBankSyncFallback { get; init; }

    /// <summary>
    /// Optional polling interval in minutes for <c>BankSyncFallbackBackgroundService</c>.
    /// Must be greater than zero when enabled.
    /// </summary>
    public int? BankSyncFallbackIntervalMinutes { get; init; }

    /// <summary>
    /// Optional HTTP timeout override in seconds for outbound banking and payment provider calls.
    /// </summary>
    public int? HttpTimeoutSeconds { get; init; }

    /// <summary>
    /// Optional Stone banking API configuration.
    /// </summary>
    public StoneBankingSettings? Stone { get; init; }

    /// <summary>
    /// Optional Pagar.me API V5 payment provider configuration.
    /// </summary>
    public PagarMeSettings? PagarMe { get; init; }
}

/// <summary>
/// Configuration settings for the Stone Open Banking read-only API integration.
/// </summary>
public sealed record StoneBankingSettings
{
    /// <summary>
    /// Optional override base URL for the Stone banking API.
    /// </summary>
    public string? ApiBaseUrl { get; init; }

    /// <summary>
    /// Optional Stone API client identifier.
    /// </summary>
    public string? ClientId { get; init; }

    /// <summary>
    /// Optional Stone API client secret.
    /// </summary>
    public string? ClientSecret { get; init; }

    /// <summary>
    /// Optional HMAC-SHA256 webhook signing secret for Stone events.
    /// </summary>
    public string? WebhookSecret { get; init; }

    /// <summary>
    /// Optional reference to an mTLS client certificate or secret manager entry.
    /// </summary>
    public string? CertificateReference { get; init; }

    /// <summary>
    /// When <see langword="true"/>, webhook ingestion returns HTTP <c>200 OK</c> instead of the default <c>202 Accepted</c>.
    /// Defaults to <see langword="false"/>.
    /// </summary>
    public bool Return200OkOnWebhook { get; init; }
}

/// <summary>
/// Configuration settings for the Pagar.me API V5 payment charge and subscription integration.
/// </summary>
public sealed record PagarMeSettings
{
    /// <summary>
    /// Optional override base URL for the Pagar.me V5 API.
    /// </summary>
    public string? ApiBaseUrl { get; init; }

    /// <summary>
    /// Optional Pagar.me account/public identifier.
    /// </summary>
    public string? ClientId { get; init; }

    /// <summary>
    /// Optional Pagar.me secret API key (used with Basic authentication or Bearer token).
    /// </summary>
    public string? ClientSecret { get; init; }

    /// <summary>
    /// Optional HMAC-SHA256 webhook signing secret for Pagar.me events.
    /// </summary>
    public string? WebhookSecret { get; init; }

    /// <summary>
    /// Optional certificate reference if required by the deployment environment.
    /// </summary>
    public string? CertificateReference { get; init; }

    /// <summary>
    /// When <see langword="true"/>, webhook ingestion returns HTTP <c>200 OK</c> instead of the default <c>202 Accepted</c>.
    /// Defaults to <see langword="false"/>.
    /// </summary>
    public bool Return200OkOnWebhook { get; init; }
}
