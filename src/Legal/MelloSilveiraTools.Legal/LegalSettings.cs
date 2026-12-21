namespace MelloSilveiraTools.Legal;

/// <summary>
/// Configuration settings controlling optional features in <c>MelloSilveiraTools.Legal</c>.
/// </summary>
public sealed record LegalSettings
{
    /// <summary>
    /// Enables optional legal exam training and study module registrations. Defaults to <see langword="false"/>.
    /// </summary>
    public bool EnableTraining { get; init; }

    /// <summary>
    /// Optional HMAC-SHA256 signing key used for short-lived document download tokens.
    /// When omitted, DI falls back to <c>JwtSettings.SigningKey</c> if registered.
    /// </summary>
    public string? DocumentDownloadSigningKey { get; init; }

    /// <summary>
    /// Optional lifetime in seconds for signed document download tokens.
    /// </summary>
    public int? DocumentDownloadTokenTtlSeconds { get; init; }
}
