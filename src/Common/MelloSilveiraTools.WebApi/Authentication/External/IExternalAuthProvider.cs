namespace MelloSilveiraTools.WebApi.Authentication.External;

/// <summary>
/// Abstraction over an external OAuth 2.0 / OpenID Connect identity provider supporting PKCE and state validation.
/// </summary>
public interface IExternalAuthProvider
{
    /// <summary>
    /// Gets the canonical provider identifier matching <c>ExternalAuthProviders</c>.
    /// </summary>
    string ProviderName { get; }

    /// <summary>
    /// Gets whether this provider is restricted to secondary linking on already-authenticated accounts
    /// (preventing anonymous account creation prior to linking, e.g. ORCID).
    /// </summary>
    bool SecondaryLinkOnly { get; }

    /// <summary>
    /// Gets whether this provider is a deterministic offline mock implementation.
    /// </summary>
    bool IsMock { get; }

    /// <summary>
    /// Constructs the provider's authorization redirect URI carrying PKCE and CSRF state parameters.
    /// </summary>
    /// <param name="request">Authorization request parameters.</param>
    /// <returns>Absolute authorization URL string.</returns>
    string BuildAuthorizationUrl(ExternalAuthorizationRequest request);

    /// <summary>
    /// Exchanges an authorization code (and PKCE verifier) for a normalized <see cref="ExternalUserIdentity"/>.
    /// </summary>
    /// <param name="request">Code exchange parameters.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Verified identity claims, or <see langword="null"/> if the exchange failed.</returns>
    Task<ExternalUserIdentity?> ExchangeCodeForIdentityAsync(ExternalTokenExchangeRequest request, CancellationToken cancellationToken = default);
}
