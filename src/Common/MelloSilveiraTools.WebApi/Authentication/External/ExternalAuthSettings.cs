namespace MelloSilveiraTools.WebApi.Authentication.External;

/// <summary>
/// Configuration settings for a standard OAuth 2.0 / OpenID Connect identity provider.
/// </summary>
public sealed record OAuthProviderSettings
{
    /// <summary>
    /// Gets the OAuth client identifier issued by the provider.
    /// </summary>
    public required string ClientId { get; init; }

    /// <summary>
    /// Gets the OAuth client secret issued by the provider.
    /// </summary>
    public required string ClientSecret { get; init; }
}

/// <summary>
/// Configuration settings for Microsoft Outlook / Entra ID OAuth/OIDC sign-in.
/// </summary>
public sealed record OutlookProviderSettings
{
    /// <summary>
    /// Gets the Microsoft Entra application (client) identifier.
    /// </summary>
    public required string ClientId { get; init; }

    /// <summary>
    /// Gets the Microsoft Entra client secret.
    /// </summary>
    public required string ClientSecret { get; init; }

    /// <summary>
    /// Gets the optional tenant identifier (defaults to <c>"common"</c> when omitted).
    /// </summary>
    public string? TenantId { get; init; }
}

/// <summary>
/// Configuration settings for Sign in with Apple using dynamically signed ES256 client secrets.
/// </summary>
public sealed record AppleProviderSettings
{
    /// <summary>
    /// Gets the Apple Developer Team ID (<c>iss</c> claim of the ES256 client secret JWT).
    /// </summary>
    public required string TeamId { get; init; }

    /// <summary>
    /// Gets the Apple Sign-In private key identifier (<c>kid</c> header).
    /// </summary>
    public required string KeyId { get; init; }

    /// <summary>
    /// Gets the Apple Services ID / client identifier (<c>sub</c> claim).
    /// </summary>
    public required string ClientId { get; init; }

    /// <summary>
    /// Gets the PEM-encoded PKCS#8 EC private key (<c>.p8</c>) used to sign ES256 client secrets.
    /// </summary>
    public required string PrivateKeyP8 { get; init; }
}

/// <summary>
/// Configuration settings for ORCID OAuth/OIDC identity linking (engineering module only).
/// </summary>
public sealed record OrcidProviderSettings
{
    /// <summary>
    /// Gets the ORCID client identifier.
    /// </summary>
    public required string ClientId { get; init; }

    /// <summary>
    /// Gets the ORCID client secret.
    /// </summary>
    public required string ClientSecret { get; init; }

    /// <summary>
    /// When <see langword="true"/>, targets <c>sandbox.orcid.org</c> instead of production <c>orcid.org</c>.
    /// </summary>
    public bool UseSandbox { get; init; }
}

/// <summary>
/// Aggregates external OAuth/OIDC authentication provider configuration.
/// </summary>
public sealed record ExternalAuthSettings
{
    /// <summary>
    /// When <see langword="true"/>, registers deterministic offline mock providers for testing and local development.
    /// </summary>
    public bool UseMockProviders { get; init; }

    /// <summary>
    /// Gets optional Google OAuth/OIDC provider settings.
    /// </summary>
    public OAuthProviderSettings? Google { get; init; }

    /// <summary>
    /// Gets optional Microsoft Outlook / Entra ID provider settings.
    /// </summary>
    public OutlookProviderSettings? Outlook { get; init; }

    /// <summary>
    /// Gets optional Sign in with Apple provider settings.
    /// </summary>
    public AppleProviderSettings? Apple { get; init; }

    /// <summary>
    /// Gets optional LinkedIn OIDC provider settings.
    /// </summary>
    public OAuthProviderSettings? LinkedIn { get; init; }

    /// <summary>
    /// Gets optional ORCID OIDC provider settings (exposed only when engineering module is enabled).
    /// </summary>
    public OrcidProviderSettings? Orcid { get; init; }
}
