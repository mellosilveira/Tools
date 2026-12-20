using System.Text.Json.Serialization;

namespace MelloSilveiraTools.WebApi.Authentication.External;

/// <summary>
/// Normalized identity claims returned by an external OAuth/OIDC identity provider.
/// </summary>
/// <param name="Provider">Canonical provider name matching <c>ExternalAuthProviders</c>.</param>
/// <param name="SubjectId">Stable immutable subject identifier issued by the provider.</param>
/// <param name="Email">Optional email address returned by the provider (may be a relay address for Apple).</param>
/// <param name="EmailVerified">Whether the provider asserts ownership of <paramref name="Email"/>.</param>
/// <param name="FullName">Optional display name returned by the provider.</param>
/// <param name="AvatarUrl">Optional profile picture URL returned by the provider.</param>
public sealed record ExternalUserIdentity(
    string Provider,
    string SubjectId,
    string? Email,
    bool EmailVerified,
    string? FullName,
    string? AvatarUrl);

/// <summary>
/// Parameters required to construct an OAuth 2.0 / OIDC authorization URL with PKCE.
/// </summary>
/// <param name="RedirectUri">Registered callback URL.</param>
/// <param name="State">Opaque CSRF state value.</param>
/// <param name="CodeChallenge">PKCE S256 code challenge.</param>
/// <param name="Nonce">Optional OIDC nonce.</param>
public sealed record ExternalAuthorizationRequest(
    string RedirectUri,
    string State,
    string CodeChallenge,
    string? Nonce = null);

/// <summary>
/// Parameters required to exchange an OAuth authorization code for a verified external identity.
/// </summary>
/// <param name="Code">Authorization code returned by the provider.</param>
/// <param name="RedirectUri">Callback URL matching the authorization request.</param>
/// <param name="CodeVerifier">PKCE code verifier matching the earlier S256 challenge.</param>
public sealed record ExternalTokenExchangeRequest(
    string Code,
    string RedirectUri,
    string CodeVerifier);

/// <summary>
/// Public metadata describing an external identity provider exposed by the host.
/// </summary>
/// <param name="Name">Canonical provider key.</param>
/// <param name="Enabled">Whether the provider is active and ready for requests.</param>
/// <param name="SecondaryLinkOnly">When <see langword="true"/>, cannot create anonymous accounts and must be linked from an authenticated session first (ORCID).</param>
/// <param name="IsMock">Whether the provider runs in offline deterministic mock mode.</param>
public sealed record ExternalAuthProviderInfo(
    string Name,
    bool Enabled,
    bool SecondaryLinkOnly,
    bool IsMock);

/// <summary>
/// Payload emitted by <c>POST /api/v1/auth/external/{provider}/callback</c>.
/// </summary>
/// <param name="Outcome">Outcome code: <c>authenticated</c>, <c>mfa_required</c>, or <c>external_link_confirmation_required</c>.</param>
/// <param name="Token">Issued JWE access or MFA challenge token when authentication succeeds.</param>
/// <param name="PendingLinkToken">Internal-only confirmation token field; excluded from JSON serialization.</param>
/// <param name="Provider">Canonical provider name.</param>
/// <param name="ProviderEmail">Email reported by the external provider, if any.</param>
/// <param name="Message">Optional human-readable guidance message.</param>
public sealed record ExternalAuthCallbackResult(
    string Outcome,
    AuthenticationToken? Token = null,
    [property: JsonIgnore] string? PendingLinkToken = null,
    string? Provider = null,
    string? ProviderEmail = null,
    string? Message = null);

/// <summary>
/// Persisted JSON metadata stored inside <c>user_action_tokens.metadata_json</c> for external link confirmations.
/// </summary>
/// <param name="Provider">Canonical external provider name.</param>
/// <param name="SubjectId">Immutable provider subject identifier.</param>
/// <param name="ProviderEmail">Optional email returned by the external provider.</param>
public sealed record ExternalLinkTokenMetadata(
    string Provider,
    string SubjectId,
    string? ProviderEmail);
