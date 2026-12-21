using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Core.Services.Email;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.WebApi.Authentication.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MelloSilveiraTools.WebApi.Authentication.External;

/// <summary>
/// Central registry and orchestration service for external OAuth/OIDC identity providers, PKCE state generation,
/// SECURITY DEFINER external-login resolution under <c>FORCE RLS</c>, and anti-auto-merge linking workflows.
/// </summary>
public interface IExternalAuthService
{
    /// <summary>
    /// Gets whether deterministic offline mock providers are active.
    /// </summary>
    bool UseMockProviders { get; }

    /// <summary>
    /// Returns metadata for all registered providers (respecting ORCID engineering-module gating).
    /// </summary>
    /// <returns>List of available external identity providers.</returns>
    IReadOnlyList<ExternalAuthProviderInfo> GetAvailableProviders();

    /// <summary>
    /// Resolves a registered provider by canonical name (case-insensitive).
    /// </summary>
    /// <param name="providerName">Canonical provider key.</param>
    /// <returns>The matching provider, or <see langword="null"/> if not enabled.</returns>
    IExternalAuthProvider? GetProvider(string providerName);

    /// <summary>
    /// Generates and caches an opaque CSRF <c>state</c> token and PKCE verifier/challenge pair.
    /// </summary>
    /// <param name="providerName">Canonical provider name.</param>
    /// <returns>Tuple containing the state token, code verifier, and S256 code challenge.</returns>
    (string State, string CodeVerifier, string CodeChallenge) CreatePkceChallenge(string providerName);

    /// <summary>
    /// Validates and consumes a previously issued CSRF <c>state</c> token for <paramref name="providerName"/>,
    /// returning its bound PKCE code verifier when valid.
    /// </summary>
    /// <param name="providerName">Canonical provider name.</param>
    /// <param name="state">Opaque CSRF state token returned by the provider.</param>
    /// <param name="codeVerifier">Bound PKCE code verifier when valid.</param>
    /// <returns><see langword="true"/> when the state existed, matched the provider, and was unexpired.</returns>
    bool TryConsumeState(string providerName, string state, out string codeVerifier);

    /// <summary>
    /// Looks up the local <c>users.id</c> linked to an external <c>(provider, subjectId)</c> pair via the
    /// <c>SECURITY DEFINER</c> PostgreSQL helper <c>public.find_user_id_by_external_login</c>.
    /// </summary>
    /// <param name="provider">Canonical provider name.</param>
    /// <param name="subjectId">Immutable provider subject identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Matching user identifier when linked; otherwise <see langword="null"/>.</returns>
    Task<long?> FindLinkedUserIdAsync(string provider, string subjectId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Handles a validated external identity during sign-in callback without ever auto-merging by email.
    /// </summary>
    /// <param name="identity">Normalized external identity claims.</param>
    /// <param name="provider">Provider instance that produced <paramref name="identity"/>.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Structured callback outcome including status code semantics.</returns>
    Task<(int HttpStatusCode, ExternalAuthCallbackResult Result)> CompleteExternalSignInAsync(
        ExternalUserIdentity identity,
        IExternalAuthProvider provider,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Default thread-safe implementation of <see cref="IExternalAuthService"/>.
/// </summary>
public sealed class ExternalAuthService : IExternalAuthService
{
    private readonly ILogger<ExternalAuthService>? _logger;
    private readonly Dictionary<string, IExternalAuthProvider> _providers;
    private readonly IRepository _repository;
    private readonly ICurrentUserProvider _currentUserProvider;
    private readonly IAuthenticationTokenService _tokenService;
    private readonly IActionTokenService _actionTokenService;
    private readonly IEmailService? _emailService;
    private readonly NpgsqlDataSource _dataSource;
    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<string, (string Provider, string Verifier, DateTimeOffset ExpiresAt)> _stateCache = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of <see cref="ExternalAuthService"/> with optional logging and email delivery.
    /// </summary>
    /// <param name="logger">Optional logger for non-secret diagnostic events.</param>
    /// <param name="providers">Registered external identity providers.</param>
    /// <param name="repository">Repository used for user and MFA queries.</param>
    /// <param name="currentUserProvider">Provider used to scope RLS operations.</param>
    /// <param name="tokenService">Token service used to emit JWE access or MFA challenge tokens.</param>
    /// <param name="actionTokenService">Service used to issue <c>external_link_confirmation</c> tokens.</param>
    /// <param name="emailService">Optional email service used to deliver link confirmation tokens out-of-band.</param>
    /// <param name="dataSource">PostgreSQL data source for <c>SECURITY DEFINER</c> lookup calls.</param>
    /// <param name="timeProvider">Mandatory time provider.</param>
    /// <param name="settings">External auth settings.</param>
    [ActivatorUtilitiesConstructor]
    public ExternalAuthService(
        ILogger<ExternalAuthService>? logger,
        IEnumerable<IExternalAuthProvider> providers,
        IRepository repository,
        ICurrentUserProvider currentUserProvider,
        IAuthenticationTokenService tokenService,
        IActionTokenService actionTokenService,
        IEmailService? emailService,
        NpgsqlDataSource dataSource,
        TimeProvider timeProvider,
        ExternalAuthSettings settings)
    {
        _logger = logger;
        _providers = new Dictionary<string, IExternalAuthProvider>(StringComparer.OrdinalIgnoreCase);
        foreach (IExternalAuthProvider provider in providers)
        {
            _providers[provider.ProviderName] = provider;
        }

        _repository = repository;
        _currentUserProvider = currentUserProvider;
        _tokenService = tokenService;
        _actionTokenService = actionTokenService;
        _emailService = emailService;
        _dataSource = dataSource;
        _timeProvider = timeProvider;
        UseMockProviders = settings.UseMockProviders;
    }

    /// <summary>
    /// Initializes a new instance of <see cref="ExternalAuthService"/> without email delivery or logging.
    /// </summary>
    /// <param name="providers">Registered external identity providers.</param>
    /// <param name="repository">Repository used for user and MFA queries.</param>
    /// <param name="currentUserProvider">Provider used to scope RLS operations.</param>
    /// <param name="tokenService">Token service used to emit JWE access or MFA challenge tokens.</param>
    /// <param name="actionTokenService">Service used to issue <c>external_link_confirmation</c> tokens.</param>
    /// <param name="dataSource">PostgreSQL data source for <c>SECURITY DEFINER</c> lookup calls.</param>
    /// <param name="timeProvider">Mandatory time provider.</param>
    /// <param name="settings">External auth settings.</param>
    public ExternalAuthService(
        IEnumerable<IExternalAuthProvider> providers,
        IRepository repository,
        ICurrentUserProvider currentUserProvider,
        IAuthenticationTokenService tokenService,
        IActionTokenService actionTokenService,
        NpgsqlDataSource dataSource,
        TimeProvider timeProvider,
        ExternalAuthSettings settings)
        : this(null, providers, repository, currentUserProvider, tokenService, actionTokenService, null, dataSource, timeProvider, settings)
    {
    }

    /// <inheritdoc/>
    public bool UseMockProviders { get; }

    /// <inheritdoc/>
    public IReadOnlyList<ExternalAuthProviderInfo> GetAvailableProviders()
    {
        List<ExternalAuthProviderInfo> list = new(_providers.Count);
        foreach (IExternalAuthProvider provider in _providers.Values)
        {
            list.Add(new ExternalAuthProviderInfo(provider.ProviderName, Enabled: true, provider.SecondaryLinkOnly, provider.IsMock));
        }

        return list;
    }

    /// <inheritdoc/>
    public IExternalAuthProvider? GetProvider(string providerName)
        => _providers.TryGetValue(providerName, out IExternalAuthProvider? provider) ? provider : null;

    /// <inheritdoc/>
    public (string State, string CodeVerifier, string CodeChallenge) CreatePkceChallenge(string providerName)
    {
        PruneExpiredStates();

        string state = ToBase64Url(RandomNumberGenerator.GetBytes(24));
        string verifier = ToBase64Url(RandomNumberGenerator.GetBytes(32));
        byte[] challengeHash = SHA256.HashData(Encoding.ASCII.GetBytes(verifier));
        string challenge = ToBase64Url(challengeHash);

        DateTimeOffset expiresAt = _timeProvider.GetUtcNow().AddMinutes(10);
        _stateCache[state] = (providerName.ToLowerInvariant(), verifier, expiresAt);
        return (state, verifier, challenge);
    }

    /// <inheritdoc/>
    public bool TryConsumeState(string providerName, string state, out string codeVerifier)
    {
        codeVerifier = string.Empty;
        if (string.IsNullOrWhiteSpace(state))
            return false;

        if (!_stateCache.TryRemove(state, out (string Provider, string Verifier, DateTimeOffset ExpiresAt) entry))
            return false;

        DateTimeOffset now = _timeProvider.GetUtcNow();
        if (entry.ExpiresAt <= now || !string.Equals(entry.Provider, providerName, StringComparison.OrdinalIgnoreCase))
            return false;

        codeVerifier = entry.Verifier;
        return true;
    }

    /// <inheritdoc/>
    public async Task<long?> FindLinkedUserIdAsync(string provider, string subjectId, CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT public.find_user_id_by_external_login(@Provider, @SubjectId);";

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlCommand command = new(sql, connection);
        command.Parameters.AddWithValue("Provider", provider.ToLowerInvariant());
        command.Parameters.AddWithValue("SubjectId", subjectId);

        object? result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return result is long userId && userId > 0L ? userId : null;
    }

    /// <inheritdoc/>
    public async Task<(int HttpStatusCode, ExternalAuthCallbackResult Result)> CompleteExternalSignInAsync(
        ExternalUserIdentity identity,
        IExternalAuthProvider provider,
        CancellationToken cancellationToken = default)
    {
        long? linkedUserId = await FindLinkedUserIdAsync(identity.Provider, identity.SubjectId, cancellationToken).ConfigureAwait(false);
        if (linkedUserId.HasValue)
        {
            UserEntity? linkedUser = await _repository.GetAsync<UserEntity>(linkedUserId.Value, cancellationToken).ConfigureAwait(false);
            if (linkedUser is null || !linkedUser.IsActive || !string.Equals(linkedUser.Status, UserStatuses.Active, StringComparison.Ordinal))
            {
                return (403, new ExternalAuthCallbackResult(
                    "account_not_active",
                    Provider: identity.Provider,
                    Message: "The linked user account is suspended, inactive, or pending approval."));
            }

            return await IssueTokenForUserAsync(linkedUser, identity.Provider, cancellationToken).ConfigureAwait(false);
        }

        // ORCID Guard: strictly secondary-link-only on an already-authenticated account.
        if (provider.SecondaryLinkOnly)
        {
            return (403, new ExternalAuthCallbackResult(
                "secondary_link_only",
                Provider: identity.Provider,
                Message: $"Provider '{identity.Provider}' can only be linked to an existing authenticated account before signing in."));
        }

        // NEVER auto-merge by email: refuse and require explicit confirmation token.
        if (!string.IsNullOrWhiteSpace(identity.Email))
        {
            string normalizedEmail = identity.Email.Trim().ToLowerInvariant();
            UserEntity? existingByEmail = await _repository
                .GetFirstOrDefaultAsync<UserEntity, UserFilter>(
                    new UserFilter { Email = normalizedEmail },
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            if (existingByEmail is not null)
            {
                string metadataJson = JsonSerializer.Serialize(new ExternalLinkTokenMetadata(identity.Provider, identity.SubjectId, normalizedEmail));
                IssuedActionToken linkToken = await _actionTokenService
                    .IssueAsync(existingByEmail.Id, ActionTokenPurposes.ExternalLinkConfirmation, companyId: null, metadataJson, cancellationToken)
                    .ConfigureAwait(false);

                await DeliverLinkConfirmationTokenAsync(existingByEmail.Id, normalizedEmail, identity.Provider, linkToken.PlaintextToken).ConfigureAwait(false);

                return (409, new ExternalAuthCallbackResult(
                    "external_link_confirmation_required",
                    PendingLinkToken: null,
                    Provider: identity.Provider,
                    ProviderEmail: normalizedEmail,
                    Message: "An account with this email already exists. Confirm linking using the token sent to your email or from an authenticated session."));
            }
        }

        // Provision a new passwordless external-only user + external login row immediately (persisting Apple sub even for privaterelay).
        string username = await GenerateUniqueUsernameAsync(identity, cancellationToken).ConfigureAwait(false);
        string? emailToPersist = string.IsNullOrWhiteSpace(identity.Email) ? null : identity.Email.Trim().ToLowerInvariant();

        UserEntity newUser = new()
        {
            Username = username,
            PasswordHash = null,
            Email = emailToPersist,
            EmailVerified = identity.EmailVerified,
            FullName = identity.FullName,
            AvatarUrl = identity.AvatarUrl,
            IsActive = true,
            IsSuperuser = false,
            Status = UserStatuses.Active
        };

        long newUserId = await _repository.InsertAsync(newUser, cancellationToken).ConfigureAwait(false);

        using (IDisposable userScope = _currentUserProvider.BeginScope(newUserId, isSuperuser: false))
        {
            UserExternalLoginEntity externalLogin = new()
            {
                UserId = newUserId,
                Provider = identity.Provider.ToLowerInvariant(),
                ProviderSubjectId = identity.SubjectId,
                ProviderEmail = emailToPersist
            };
            await _repository.InsertAsync(externalLogin, cancellationToken).ConfigureAwait(false);
        }

        UserEntity createdUser = newUser with { Id = newUserId };
        return await IssueTokenForUserAsync(createdUser, identity.Provider, cancellationToken).ConfigureAwait(false);
    }

    private async Task<(int HttpStatusCode, ExternalAuthCallbackResult Result)> IssueTokenForUserAsync(
        UserEntity user,
        string providerName,
        CancellationToken cancellationToken)
    {
        using IDisposable userScope = _currentUserProvider.BeginScope(user.Id, isSuperuser: false);
        UserMfaSettingsEntity? mfa = await _repository
            .GetFirstOrDefaultAsync<UserMfaSettingsEntity, UserMfaSettingsFilter>(
                new UserMfaSettingsFilter { UserId = user.Id, IsEnabled = true },
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (mfa is not null && mfa.IsEnabled)
        {
            AuthenticationToken challenge = _tokenService.GenerateMfaChallengeToken(user.Id, companyId: null, companyRole: null);
            return (200, new ExternalAuthCallbackResult("mfa_required", Token: challenge, Provider: providerName));
        }

        AuthenticationToken accessToken = _tokenService.GenerateAccessToken(user.Id, companyId: null, companyRole: null, mfaVerified: false);
        return (200, new ExternalAuthCallbackResult("authenticated", Token: accessToken, Provider: providerName));
    }

    private async Task DeliverLinkConfirmationTokenAsync(long userId, string email, string provider, string plaintextToken)
    {
        if (_emailService is null)
        {
            _logger?.LogInformation(
                "External link confirmation required for user {UserId} and provider {Provider}; email service is not configured so no confirmation email was dispatched.",
                userId,
                provider);
            return;
        }

        try
        {
            await _emailService.SendAsync(
                email,
                "Confirm External Account Link",
                $"A sign-in attempt with provider '{provider}' matched your account email. Use this single-use confirmation token to link the provider: <code>{plaintextToken}</code>",
                isBodyHtml: true).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Failed to deliver external link confirmation email for user {UserId} and provider {Provider}.", userId, provider);
        }
    }

    private async Task<string> GenerateUniqueUsernameAsync(ExternalUserIdentity identity, CancellationToken cancellationToken)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{identity.Provider}:{identity.SubjectId}"));
        string suffix = Convert.ToHexStringLower(hash)[..8];
        string candidate = $"{identity.Provider}_{suffix}";

        UserEntity? existing = await _repository
            .GetFirstOrDefaultAsync<UserEntity, UserFilter>(new UserFilter { Username = candidate }, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (existing is null)
            return candidate;

        return $"{identity.Provider}_{suffix}_{RandomNumberGenerator.GetInt32(1000, 9999)}";
    }

    private void PruneExpiredStates()
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        foreach (KeyValuePair<string, (string Provider, string Verifier, DateTimeOffset ExpiresAt)> entry in _stateCache)
        {
            if (entry.Value.ExpiresAt <= now)
                _stateCache.TryRemove(entry.Key, out _);
        }
    }

    private static string ToBase64Url(byte[] bytes)
        => Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
}
