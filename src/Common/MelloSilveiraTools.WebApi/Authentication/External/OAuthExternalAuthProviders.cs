using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.WebApi.Infrastructure.ResiliencePipelines;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MelloSilveiraTools.WebApi.Authentication.External;

/// <summary>
/// Shared AOT-clean HTTP and JWT-payload parsing helpers for external OAuth/OIDC providers.
/// </summary>
internal static class OAuthProviderHttpHelper
{
    internal static async Task<JsonDocument?> PostFormForJsonAsync(
        HttpClient httpClient,
        ApiServiceAgentResiliencePipeline resiliencePipeline,
        string url,
        Dictionary<string, string> formFields,
        CancellationToken cancellationToken)
    {
        return await resiliencePipeline.ExecuteAsync(async resilienceContext =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            using FormUrlEncodedContent content = new(formFields);
            using HttpRequestMessage request = new(HttpMethod.Post, url) { Content = content };
            request.Headers.Accept.ParseAdd("application/json");
            using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return null;

            string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return string.IsNullOrWhiteSpace(body) ? null : JsonDocument.Parse(body);
        }).ConfigureAwait(false);
    }

    internal static async Task<JsonDocument?> GetJsonWithBearerAsync(
        HttpClient httpClient,
        ApiServiceAgentResiliencePipeline resiliencePipeline,
        string url,
        string accessToken,
        CancellationToken cancellationToken)
    {
        return await resiliencePipeline.ExecuteAsync(async resilienceContext =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            using HttpRequestMessage request = new(HttpMethod.Get, url);
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
            request.Headers.Accept.ParseAdd("application/json");
            using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return null;

            string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return string.IsNullOrWhiteSpace(body) ? null : JsonDocument.Parse(body);
        }).ConfigureAwait(false);
    }

    internal static string? GetString(JsonElement root, string propertyName)
        => root.TryGetProperty(propertyName, out JsonElement element) && element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;

    internal static bool GetBool(JsonElement root, string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out JsonElement element))
            return false;

        return element.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.String => string.Equals(element.GetString(), "true", StringComparison.OrdinalIgnoreCase),
            _ => false
        };
    }

    internal static JsonDocument? DecodeJwtPayload(string jwt)
    {
        string[] parts = jwt.Split('.');
        if (parts.Length < 2)
            return null;

        string payload = parts[1].Replace('-', '+').Replace('_', '/');
        switch (payload.Length % 4)
        {
            case 2: payload += "=="; break;
            case 3: payload += "="; break;
        }

        byte[] bytes = Convert.FromBase64String(payload);
        return JsonDocument.Parse(bytes);
    }
}

/// <summary>
/// Real AOT-clean Google OAuth 2.0 / OIDC provider reading <c>sub</c> and <c>email_verified</c>.
/// </summary>
/// <param name="settings">Google OAuth credentials.</param>
/// <param name="httpClient">HTTP client for token and userinfo calls.</param>
/// <param name="resiliencePipeline">Polly v8 resilience pipeline.</param>
public sealed class GoogleExternalAuthProvider(
    OAuthProviderSettings settings,
    HttpClient httpClient,
    ApiServiceAgentResiliencePipeline resiliencePipeline) : IExternalAuthProvider
{
    private const string AuthorizeEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
    private const string TokenEndpoint = "https://oauth2.googleapis.com/token";
    private const string UserInfoEndpoint = "https://openidconnect.googleapis.com/v1/userinfo";

    /// <inheritdoc/>
    public string ProviderName => ExternalAuthProviders.Google;

    /// <inheritdoc/>
    public bool SecondaryLinkOnly => false;

    /// <inheritdoc/>
    public bool IsMock => false;

    /// <inheritdoc/>
    public string BuildAuthorizationUrl(ExternalAuthorizationRequest request)
        => $"{AuthorizeEndpoint}?client_id={Uri.EscapeDataString(settings.ClientId)}"
           + $"&redirect_uri={Uri.EscapeDataString(request.RedirectUri)}"
           + "&response_type=code&scope=openid%20email%20profile"
           + $"&state={Uri.EscapeDataString(request.State)}"
           + $"&code_challenge={Uri.EscapeDataString(request.CodeChallenge)}&code_challenge_method=S256";

    /// <inheritdoc/>
    public async Task<ExternalUserIdentity?> ExchangeCodeForIdentityAsync(ExternalTokenExchangeRequest request, CancellationToken cancellationToken = default)
    {
        Dictionary<string, string> form = new()
        {
            ["grant_type"] = "authorization_code",
            ["code"] = request.Code,
            ["client_id"] = settings.ClientId,
            ["client_secret"] = settings.ClientSecret,
            ["redirect_uri"] = request.RedirectUri,
            ["code_verifier"] = request.CodeVerifier
        };

        using JsonDocument? tokenDoc = await OAuthProviderHttpHelper.PostFormForJsonAsync(httpClient, resiliencePipeline, TokenEndpoint, form, cancellationToken).ConfigureAwait(false);
        if (tokenDoc is null)
            return null;

        string? accessToken = OAuthProviderHttpHelper.GetString(tokenDoc.RootElement, "access_token");
        if (string.IsNullOrWhiteSpace(accessToken))
            return null;

        using JsonDocument? userInfoDoc = await OAuthProviderHttpHelper.GetJsonWithBearerAsync(httpClient, resiliencePipeline, UserInfoEndpoint, accessToken, cancellationToken).ConfigureAwait(false);
        if (userInfoDoc is null)
            return null;

        JsonElement root = userInfoDoc.RootElement;
        string? sub = OAuthProviderHttpHelper.GetString(root, "sub");
        if (string.IsNullOrWhiteSpace(sub))
            return null;

        return new ExternalUserIdentity(
            ProviderName,
            sub,
            OAuthProviderHttpHelper.GetString(root, "email"),
            OAuthProviderHttpHelper.GetBool(root, "email_verified"),
            OAuthProviderHttpHelper.GetString(root, "name"),
            OAuthProviderHttpHelper.GetString(root, "picture"));
    }
}

/// <summary>
/// Real AOT-clean Microsoft Outlook / Entra ID OAuth/OIDC provider using composite <c>tid:oid</c> subject identifiers.
/// </summary>
/// <param name="settings">Microsoft Entra credentials.</param>
/// <param name="httpClient">HTTP client for token exchange.</param>
/// <param name="resiliencePipeline">Polly v8 resilience pipeline.</param>
public sealed class OutlookExternalAuthProvider(
    OutlookProviderSettings settings,
    HttpClient httpClient,
    ApiServiceAgentResiliencePipeline resiliencePipeline) : IExternalAuthProvider
{
    private readonly string _tenant = string.IsNullOrWhiteSpace(settings.TenantId) ? "common" : settings.TenantId.Trim();

    /// <inheritdoc/>
    public string ProviderName => ExternalAuthProviders.Outlook;

    /// <inheritdoc/>
    public bool SecondaryLinkOnly => false;

    /// <inheritdoc/>
    public bool IsMock => false;

    /// <inheritdoc/>
    public string BuildAuthorizationUrl(ExternalAuthorizationRequest request)
        => $"https://login.microsoftonline.com/{Uri.EscapeDataString(_tenant)}/oauth2/v2.0/authorize"
           + $"?client_id={Uri.EscapeDataString(settings.ClientId)}"
           + $"&redirect_uri={Uri.EscapeDataString(request.RedirectUri)}"
           + "&response_type=code&scope=openid%20email%20profile"
           + $"&state={Uri.EscapeDataString(request.State)}"
           + $"&code_challenge={Uri.EscapeDataString(request.CodeChallenge)}&code_challenge_method=S256";

    /// <inheritdoc/>
    public async Task<ExternalUserIdentity?> ExchangeCodeForIdentityAsync(ExternalTokenExchangeRequest request, CancellationToken cancellationToken = default)
    {
        string tokenUrl = $"https://login.microsoftonline.com/{Uri.EscapeDataString(_tenant)}/oauth2/v2.0/token";
        Dictionary<string, string> form = new()
        {
            ["grant_type"] = "authorization_code",
            ["code"] = request.Code,
            ["client_id"] = settings.ClientId,
            ["client_secret"] = settings.ClientSecret,
            ["redirect_uri"] = request.RedirectUri,
            ["code_verifier"] = request.CodeVerifier
        };

        using JsonDocument? tokenDoc = await OAuthProviderHttpHelper.PostFormForJsonAsync(httpClient, resiliencePipeline, tokenUrl, form, cancellationToken).ConfigureAwait(false);
        if (tokenDoc is null)
            return null;

        string? idToken = OAuthProviderHttpHelper.GetString(tokenDoc.RootElement, "id_token");
        if (string.IsNullOrWhiteSpace(idToken))
            return null;

        using JsonDocument? claimsDoc = OAuthProviderHttpHelper.DecodeJwtPayload(idToken);
        if (claimsDoc is null)
            return null;

        JsonElement root = claimsDoc.RootElement;
        string? oid = OAuthProviderHttpHelper.GetString(root, "oid");
        string? tid = OAuthProviderHttpHelper.GetString(root, "tid");
        string? sub = !string.IsNullOrWhiteSpace(oid) && !string.IsNullOrWhiteSpace(tid)
            ? $"{tid}:{oid}"
            : OAuthProviderHttpHelper.GetString(root, "sub");

        if (string.IsNullOrWhiteSpace(sub))
            return null;

        string? email = OAuthProviderHttpHelper.GetString(root, "email")
            ?? OAuthProviderHttpHelper.GetString(root, "preferred_username");

        return new ExternalUserIdentity(
            ProviderName,
            sub,
            email,
            EmailVerified: !string.IsNullOrWhiteSpace(email),
            FullName: OAuthProviderHttpHelper.GetString(root, "name"),
            AvatarUrl: null);
    }
}

/// <summary>
/// Real AOT-clean Sign in with Apple provider supporting <c>response_mode=form_post</c>,
/// dynamic ES256 client-secret JWT generation (max 6 months via <see cref="TimeProvider"/>),
/// and immediate persistence of Apple's stable <c>sub</c> claim (including <c>@privaterelay.appleid.com</c>).
/// </summary>
/// <param name="settings">Apple Developer credentials and PKCS#8 private key.</param>
/// <param name="timeProvider">Mandatory time provider used to mint ES256 client secrets.</param>
/// <param name="httpClient">HTTP client for token exchange.</param>
/// <param name="resiliencePipeline">Polly v8 resilience pipeline.</param>
public sealed class AppleExternalAuthProvider(
    AppleProviderSettings settings,
    TimeProvider timeProvider,
    HttpClient httpClient,
    ApiServiceAgentResiliencePipeline resiliencePipeline) : IExternalAuthProvider
{
    private const string AuthorizeEndpoint = "https://appleid.apple.com/auth/authorize";
    private const string TokenEndpoint = "https://appleid.apple.com/auth/token";
    private const string AppleAudience = "https://appleid.apple.com";
    private static readonly TimeSpan MaxClientSecretLifetime = TimeSpan.FromDays(180);
    private static readonly JsonWebTokenHandler _jwtHandler = new();

    /// <inheritdoc/>
    public string ProviderName => ExternalAuthProviders.Apple;

    /// <inheritdoc/>
    public bool SecondaryLinkOnly => false;

    /// <inheritdoc/>
    public bool IsMock => false;

    /// <inheritdoc/>
    public string BuildAuthorizationUrl(ExternalAuthorizationRequest request)
        => $"{AuthorizeEndpoint}?client_id={Uri.EscapeDataString(settings.ClientId)}"
           + $"&redirect_uri={Uri.EscapeDataString(request.RedirectUri)}"
           + "&response_type=code&response_mode=form_post&scope=name%20email"
           + $"&state={Uri.EscapeDataString(request.State)}";

    /// <summary>
    /// Dynamically generates an ES256-signed Apple <c>client_secret</c> JWT valid for at most 180 days (6 months).
    /// </summary>
    /// <returns>Compact serialized ES256 JWT string.</returns>
    public string GenerateClientSecretJwt()
    {
        DateTimeOffset utcNow = timeProvider.GetUtcNow();
        DateTimeOffset expiresAt = utcNow.Add(MaxClientSecretLifetime);

        using ECDsa ecdsa = ECDsa.Create();
        ecdsa.ImportFromPem(settings.PrivateKeyP8);
        ECDsaSecurityKey key = new(ecdsa) { KeyId = settings.KeyId };

        SecurityTokenDescriptor descriptor = new()
        {
            Issuer = settings.TeamId,
            Audience = AppleAudience,
            Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, settings.ClientId)]),
            IssuedAt = utcNow.UtcDateTime,
            NotBefore = utcNow.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.EcdsaSha256)
        };

        return _jwtHandler.CreateToken(descriptor);
    }

    /// <inheritdoc/>
    public async Task<ExternalUserIdentity?> ExchangeCodeForIdentityAsync(ExternalTokenExchangeRequest request, CancellationToken cancellationToken = default)
    {
        string clientSecret = GenerateClientSecretJwt();
        Dictionary<string, string> form = new()
        {
            ["grant_type"] = "authorization_code",
            ["code"] = request.Code,
            ["client_id"] = settings.ClientId,
            ["client_secret"] = clientSecret,
            ["redirect_uri"] = request.RedirectUri
        };

        using JsonDocument? tokenDoc = await OAuthProviderHttpHelper.PostFormForJsonAsync(httpClient, resiliencePipeline, TokenEndpoint, form, cancellationToken).ConfigureAwait(false);
        if (tokenDoc is null)
            return null;

        string? idToken = OAuthProviderHttpHelper.GetString(tokenDoc.RootElement, "id_token");
        if (string.IsNullOrWhiteSpace(idToken))
            return null;

        using JsonDocument? claimsDoc = OAuthProviderHttpHelper.DecodeJwtPayload(idToken);
        if (claimsDoc is null)
            return null;

        JsonElement root = claimsDoc.RootElement;
        string? sub = OAuthProviderHttpHelper.GetString(root, "sub");
        if (string.IsNullOrWhiteSpace(sub))
            return null;

        string? email = OAuthProviderHttpHelper.GetString(root, "email");
        bool emailVerified = OAuthProviderHttpHelper.GetBool(root, "email_verified");

        return new ExternalUserIdentity(ProviderName, sub, email, emailVerified, FullName: null, AvatarUrl: null);
    }
}

/// <summary>
/// Real AOT-clean LinkedIn OIDC provider reading claims from <c>/v2/userinfo</c>.
/// </summary>
/// <param name="settings">LinkedIn OAuth credentials.</param>
/// <param name="httpClient">HTTP client for token and userinfo requests.</param>
/// <param name="resiliencePipeline">Polly v8 resilience pipeline.</param>
public sealed class LinkedInExternalAuthProvider(
    OAuthProviderSettings settings,
    HttpClient httpClient,
    ApiServiceAgentResiliencePipeline resiliencePipeline) : IExternalAuthProvider
{
    private const string AuthorizeEndpoint = "https://www.linkedin.com/oauth/v2/authorization";
    private const string TokenEndpoint = "https://www.linkedin.com/oauth/v2/accessToken";
    private const string UserInfoEndpoint = "https://api.linkedin.com/v2/userinfo";

    /// <inheritdoc/>
    public string ProviderName => ExternalAuthProviders.Linkedin;

    /// <inheritdoc/>
    public bool SecondaryLinkOnly => false;

    /// <inheritdoc/>
    public bool IsMock => false;

    /// <inheritdoc/>
    public string BuildAuthorizationUrl(ExternalAuthorizationRequest request)
        => $"{AuthorizeEndpoint}?client_id={Uri.EscapeDataString(settings.ClientId)}"
           + $"&redirect_uri={Uri.EscapeDataString(request.RedirectUri)}"
           + "&response_type=code&scope=openid%20profile%20email"
           + $"&state={Uri.EscapeDataString(request.State)}";

    /// <inheritdoc/>
    public async Task<ExternalUserIdentity?> ExchangeCodeForIdentityAsync(ExternalTokenExchangeRequest request, CancellationToken cancellationToken = default)
    {
        Dictionary<string, string> form = new()
        {
            ["grant_type"] = "authorization_code",
            ["code"] = request.Code,
            ["client_id"] = settings.ClientId,
            ["client_secret"] = settings.ClientSecret,
            ["redirect_uri"] = request.RedirectUri
        };

        using JsonDocument? tokenDoc = await OAuthProviderHttpHelper.PostFormForJsonAsync(httpClient, resiliencePipeline, TokenEndpoint, form, cancellationToken).ConfigureAwait(false);
        if (tokenDoc is null)
            return null;

        string? accessToken = OAuthProviderHttpHelper.GetString(tokenDoc.RootElement, "access_token");
        if (string.IsNullOrWhiteSpace(accessToken))
            return null;

        using JsonDocument? userInfoDoc = await OAuthProviderHttpHelper.GetJsonWithBearerAsync(httpClient, resiliencePipeline, UserInfoEndpoint, accessToken, cancellationToken).ConfigureAwait(false);
        if (userInfoDoc is null)
            return null;

        JsonElement root = userInfoDoc.RootElement;
        string? sub = OAuthProviderHttpHelper.GetString(root, "sub");
        if (string.IsNullOrWhiteSpace(sub))
            return null;

        return new ExternalUserIdentity(
            ProviderName,
            sub,
            OAuthProviderHttpHelper.GetString(root, "email"),
            OAuthProviderHttpHelper.GetBool(root, "email_verified"),
            OAuthProviderHttpHelper.GetString(root, "name"),
            OAuthProviderHttpHelper.GetString(root, "picture"));
    }
}

/// <summary>
/// Real AOT-clean ORCID OAuth/OIDC provider supporting production (<c>orcid.org</c>) and sandbox (<c>sandbox.orcid.org</c>).
/// Strictly marked as <see cref="SecondaryLinkOnly"/> so anonymous accounts cannot be created via ORCID.
/// </summary>
/// <param name="settings">ORCID OAuth credentials.</param>
/// <param name="httpClient">HTTP client for token exchange.</param>
/// <param name="resiliencePipeline">Polly v8 resilience pipeline.</param>
public sealed class OrcidExternalAuthProvider(
    OrcidProviderSettings settings,
    HttpClient httpClient,
    ApiServiceAgentResiliencePipeline resiliencePipeline) : IExternalAuthProvider
{
    private readonly string _baseHost = settings.UseSandbox ? "https://sandbox.orcid.org" : "https://orcid.org";

    /// <inheritdoc/>
    public string ProviderName => ExternalAuthProviders.Orcid;

    /// <inheritdoc/>
    public bool SecondaryLinkOnly => true;

    /// <inheritdoc/>
    public bool IsMock => false;

    /// <inheritdoc/>
    public string BuildAuthorizationUrl(ExternalAuthorizationRequest request)
        => $"{_baseHost}/oauth/authorize?client_id={Uri.EscapeDataString(settings.ClientId)}"
           + $"&redirect_uri={Uri.EscapeDataString(request.RedirectUri)}"
           + "&response_type=code&scope=openid"
           + $"&state={Uri.EscapeDataString(request.State)}";

    /// <inheritdoc/>
    public async Task<ExternalUserIdentity?> ExchangeCodeForIdentityAsync(ExternalTokenExchangeRequest request, CancellationToken cancellationToken = default)
    {
        string tokenUrl = $"{_baseHost}/oauth/token";
        Dictionary<string, string> form = new()
        {
            ["grant_type"] = "authorization_code",
            ["code"] = request.Code,
            ["client_id"] = settings.ClientId,
            ["client_secret"] = settings.ClientSecret,
            ["redirect_uri"] = request.RedirectUri
        };

        using JsonDocument? tokenDoc = await OAuthProviderHttpHelper.PostFormForJsonAsync(httpClient, resiliencePipeline, tokenUrl, form, cancellationToken).ConfigureAwait(false);
        if (tokenDoc is null)
            return null;

        JsonElement root = tokenDoc.RootElement;
        string? orcid = OAuthProviderHttpHelper.GetString(root, "orcid");
        string? name = OAuthProviderHttpHelper.GetString(root, "name");
        if (string.IsNullOrWhiteSpace(orcid))
            return null;

        return new ExternalUserIdentity(ProviderName, orcid, Email: null, EmailVerified: false, FullName: name, AvatarUrl: null);
    }
}
