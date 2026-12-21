using MelloSilveiraTools.Core.ExtensionMethods;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.WebApi.Authentication;
using MelloSilveiraTools.WebApi.Authentication.External;
using MelloSilveiraTools.WebApi.Authentication.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using System.Text.Json;

namespace MelloSilveiraTools.WebApi.Application.Endpoints;

/// <summary>
/// Response payload returned by <c>GET /api/v1/auth/external/{provider}/authorize</c>.
/// </summary>
/// <param name="Provider">Canonical provider key.</param>
/// <param name="AuthorizationUrl">Provider authorization redirect URI carrying PKCE and state.</param>
/// <param name="State">Opaque CSRF state value that must be echoed on callback.</param>
/// <param name="CodeChallenge">PKCE S256 challenge sent to the provider.</param>
public sealed record ExternalAuthorizeResponse(string Provider, string AuthorizationUrl, string State, string CodeChallenge);

/// <summary>
/// Request payload for <c>POST /api/v1/auth/external/{provider}/callback</c> and <c>/link</c>.
/// </summary>
/// <param name="Code">Authorization code returned by the external provider.</param>
/// <param name="RedirectUri">Callback URL matching the authorize request.</param>
/// <param name="State">Optional CSRF state value returned by the provider.</param>
/// <param name="CodeVerifier">Optional explicit PKCE verifier when not resolved from server state cache.</param>
public sealed record ExternalCallbackRequest(string Code, string RedirectUri, string? State = null, string? CodeVerifier = null);

/// <summary>
/// Request payload for confirming an external login link using a single-use confirmation token.
/// </summary>
/// <param name="ConfirmationToken">Single-use <c>external_link_confirmation</c> token.</param>
public sealed record ConfirmExternalLinkRequest(string ConfirmationToken);

/// <summary>
/// Safe 409 Conflict payload returned when an external identity matches an existing account email.
/// Deliberately omits the confirmation token, which is delivered strictly out-of-band via email.
/// </summary>
/// <param name="Code">Stable machine-readable conflict code (<c>external_link_confirmation_required</c>).</param>
/// <param name="Provider">Canonical external provider key.</param>
/// <param name="Message">Human-readable guidance message.</param>
public sealed record ExternalLinkConflictResponse(string Code, string? Provider, string Message);

/// <summary>
/// Summary of an external identity provider currently linked to the authenticated user.
/// </summary>
/// <param name="Provider">Canonical external provider key.</param>
/// <param name="ProviderEmail">Optional email address reported by the external provider.</param>
/// <param name="CreationTimestamp">UTC timestamp when the link was created.</param>
public sealed record LinkedExternalProviderInfo(string Provider, string? ProviderEmail, DateTimeOffset CreationTimestamp);

/// <summary>
/// Maps external OAuth/OIDC authentication, PKCE, and secondary account-linking endpoints under <c>/api/v1/auth/external</c>.
/// </summary>
public static class ExternalAuthEndpoints
{
    /// <summary>
    /// Maps <c>GET /providers</c>, <c>GET /linked</c>, <c>GET /{provider}/authorize</c>, <c>POST /{provider}/callback</c>,
    /// <c>POST /{provider}/link</c>, <c>POST /{provider}/confirm-link</c>, and <c>DELETE /{provider}/link</c>.
    /// </summary>
    /// <param name="builder">Endpoint route builder.</param>
    /// <param name="pattern">Route prefix; defaults to <c>"/api/v1/auth/external"</c>.</param>
    /// <returns>The created <see cref="RouteGroupBuilder"/>.</returns>
    public static RouteGroupBuilder MapExternalAuthEndpoints(
        this IEndpointRouteBuilder builder,
        string pattern = "/api/v1/auth/external")
    {
        RouteGroupBuilder group = builder.MapGroup(pattern).WithTags("ExternalAuth");

        group.MapGet("/providers", ([FromServices] IExternalAuthService externalAuthService) =>
        {
            IReadOnlyList<ExternalAuthProviderInfo> providers = externalAuthService.GetAvailableProviders();
            return Result.CreateSuccessOk(providers).ToHttpResult();
        })
        .AllowAnonymous()
        .Produces<Result<IReadOnlyList<ExternalAuthProviderInfo>>>(StatusCodes.Status200OK)
        .WithName("ExternalAuthProviders")
        .WithSummary("Lists enabled external OAuth/OIDC providers (respecting ORCID engineering-module gating).");

        group.MapGet("/linked", async (
            HttpContext httpContext,
            [FromServices] ICurrentUserProvider currentUserProvider,
            [FromServices] IRepository repository) =>
        {
            long? userId = currentUserProvider.GetCurrentUserId();
            if (userId is null)
                return Result.CreateUnauthorized("Authentication required.").ToHttpResult();

            List<LinkedExternalProviderInfo> linked = [];
            await foreach (UserExternalLoginEntity entry in repository.GetAsync<UserExternalLoginEntity, UserExternalLoginFilter>(
                new UserExternalLoginFilter { UserId = userId.Value },
                cancellationToken: httpContext.RequestAborted))
            {
                linked.Add(new LinkedExternalProviderInfo(entry.Provider, entry.ProviderEmail, entry.CreationTimestamp));
            }

            return Result.CreateSuccessOk(linked).ToHttpResult();
        })
        .RequireAuthorization()
        .Produces<Result<List<LinkedExternalProviderInfo>>>(StatusCodes.Status200OK)
        .WithName("ExternalAuthLinked")
        .WithSummary("Lists external identity providers linked to the authenticated caller.");

        group.MapGet("/{provider}/authorize", (
            string provider,
            [FromQuery] string redirectUri,
            [FromServices] IExternalAuthService externalAuthService) =>
        {
            IExternalAuthProvider? authProvider = externalAuthService.GetProvider(provider);
            if (authProvider is null)
                return Result.CreateNotFound($"External provider '{provider}' is not enabled.").ToHttpResult();

            if (string.IsNullOrWhiteSpace(redirectUri))
                return Result.CreateBadRequest("Query parameter 'redirectUri' is required.").ToHttpResult();

            (string state, string _, string codeChallenge) = externalAuthService.CreatePkceChallenge(authProvider.ProviderName);
            string url = authProvider.BuildAuthorizationUrl(new ExternalAuthorizationRequest(redirectUri, state, codeChallenge));
            return Result.CreateSuccessOk(new ExternalAuthorizeResponse(authProvider.ProviderName, url, state, codeChallenge)).ToHttpResult();
        })
        .AllowAnonymous()
        .Produces<Result<ExternalAuthorizeResponse>>(StatusCodes.Status200OK)
        .WithName("ExternalAuthAuthorize")
        .WithSummary("Generates a PKCE + state authorization URL for the requested external identity provider.");

        group.MapPost("/{provider}/callback", async (
            string provider,
            HttpContext httpContext,
            [FromServices] IExternalAuthService externalAuthService) =>
        {
            IExternalAuthProvider? authProvider = externalAuthService.GetProvider(provider);
            if (authProvider is null)
                return Result.CreateNotFound($"External provider '{provider}' is not enabled.").ToHttpResult();

            ExternalCallbackRequest? callbackRequest = await ReadCallbackRequestAsync(httpContext).ConfigureAwait(false);
            if (callbackRequest is null || string.IsNullOrWhiteSpace(callbackRequest.Code))
                return Result.CreateBadRequest("Authorization code is required.").ToHttpResult();

            string codeVerifier = callbackRequest.CodeVerifier ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(callbackRequest.State))
            {
                bool stateValid = externalAuthService.TryConsumeState(authProvider.ProviderName, callbackRequest.State, out string cachedVerifier);
                if (!stateValid && !authProvider.IsMock)
                    return Result.CreateUnauthorized("Invalid or expired OAuth state parameter.").ToHttpResult();

                if (stateValid)
                    codeVerifier = cachedVerifier;
            }

            ExternalUserIdentity? identity = await authProvider
                .ExchangeCodeForIdentityAsync(
                    new ExternalTokenExchangeRequest(callbackRequest.Code, callbackRequest.RedirectUri, codeVerifier),
                    httpContext.RequestAborted)
                .ConfigureAwait(false);

            if (identity is null)
                return Result.CreateUnauthorized($"Failed to validate authorization code with provider '{authProvider.ProviderName}'.").ToHttpResult();

            (int statusCode, ExternalAuthCallbackResult callbackResult) = await externalAuthService
                .CompleteExternalSignInAsync(identity, authProvider, httpContext.RequestAborted)
                .ConfigureAwait(false);

            return statusCode switch
            {
                StatusCodes.Status200OK => Result.CreateSuccessOk(callbackResult).ToHttpResult(),
                StatusCodes.Status409Conflict => Results.Json(
                    new ExternalLinkConflictResponse(
                        callbackResult.Outcome,
                        callbackResult.Provider,
                        callbackResult.Message ?? "External link confirmation required."),
                    statusCode: StatusCodes.Status409Conflict),
                StatusCodes.Status403Forbidden => Results.Json(
                    new Result<ExternalAuthCallbackResult>
                    {
                        Success = false,
                        StatusCode = StatusCode.Forbidden,
                        Data = callbackResult,
                        Messages = callbackResult.Message is null ? [] : [callbackResult.Message]
                    },
                    statusCode: StatusCodes.Status403Forbidden),
                _ => Result.CreateUnauthorized(callbackResult.Message ?? "External authentication failed.").ToHttpResult()
            };
        })
        .AllowAnonymous()
        .Produces<Result<ExternalAuthCallbackResult>>(StatusCodes.Status200OK)
        .Produces<ExternalLinkConflictResponse>(StatusCodes.Status409Conflict)
        .WithName("ExternalAuthCallback")
        .WithSummary("Completes an external OAuth/OIDC callback (JSON or Apple form_post) without email auto-merging.");

        group.MapPost("/{provider}/link", async (
            string provider,
            HttpContext httpContext,
            [FromServices] ICurrentUserProvider currentUserProvider,
            [FromServices] IExternalAuthService externalAuthService,
            [FromServices] IRepository repository,
            [FromBody] ExternalCallbackRequest request) =>
        {
            long? userId = currentUserProvider.GetCurrentUserId();
            if (userId is null)
                return Result.CreateUnauthorized("Authentication required.").ToHttpResult();

            IExternalAuthProvider? authProvider = externalAuthService.GetProvider(provider);
            if (authProvider is null)
                return Result.CreateNotFound($"External provider '{provider}' is not enabled.").ToHttpResult();

            if (string.IsNullOrWhiteSpace(request.Code))
                return Result.CreateBadRequest("Authorization code is required.").ToHttpResult();

            string codeVerifier = request.CodeVerifier ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(request.State)
                && externalAuthService.TryConsumeState(authProvider.ProviderName, request.State, out string cachedVerifier))
            {
                codeVerifier = cachedVerifier;
            }

            ExternalUserIdentity? identity = await authProvider
                .ExchangeCodeForIdentityAsync(
                    new ExternalTokenExchangeRequest(request.Code, request.RedirectUri, codeVerifier),
                    httpContext.RequestAborted)
                .ConfigureAwait(false);

            if (identity is null)
                return Result.CreateUnauthorized("Failed to validate authorization code.").ToHttpResult();

            long? existingOwnerId = await externalAuthService
                .FindLinkedUserIdAsync(identity.Provider, identity.SubjectId, httpContext.RequestAborted)
                .ConfigureAwait(false);

            if (existingOwnerId.HasValue && existingOwnerId.Value != userId.Value)
                return Result.CreateConflict("This external identity is already linked to another user account.").ToHttpResult();

            if (existingOwnerId.HasValue && existingOwnerId.Value == userId.Value)
                return Result.CreateSuccessOk().ToHttpResult();

            UserExternalLoginEntity loginEntity = new()
            {
                UserId = userId.Value,
                Provider = identity.Provider.ToLowerInvariant(),
                ProviderSubjectId = identity.SubjectId,
                ProviderEmail = identity.Email?.Trim().ToLowerInvariant()
            };
            await repository.InsertAsync(loginEntity, httpContext.RequestAborted).ConfigureAwait(false);

            AuditLogEntity audit = new()
            {
                CompanyId = currentUserProvider.GetCurrentCompanyId(),
                UserId = userId.Value,
                Action = "external_link",
                EntityName = "user_external_logins",
                EntityId = identity.Provider,
                DetailsJson = JsonSerializer.Serialize(new { provider = identity.Provider }),
                IpAddress = httpContext.Connection.RemoteIpAddress?.ToString()
            };
            await repository.InsertAsync(audit, httpContext.RequestAborted).ConfigureAwait(false);

            return Result.CreateSuccessOk().ToHttpResult();
        })
        .RequireAuthorization()
        .Produces<Result>(StatusCodes.Status200OK)
        .Produces<Result>(StatusCodes.Status409Conflict)
        .WithName("ExternalAuthLink")
        .WithSummary("Links an external identity provider (including secondary-only ORCID) to the authenticated user.");

        group.MapPost("/{provider}/confirm-link", async (
            string provider,
            HttpContext httpContext,
            [FromServices] IActionTokenService actionTokenService,
            [FromServices] ICurrentUserProvider currentUserProvider,
            [FromServices] IRepository repository,
            [FromServices] IAuthenticationTokenService tokenService,
            [FromBody] ConfirmExternalLinkRequest request) =>
        {
            if (string.IsNullOrWhiteSpace(request.ConfirmationToken))
                return Result.CreateBadRequest("Confirmation token is required.").ToHttpResult();

            UserActionTokenEntity? consumed = await actionTokenService
                .ConsumeAsync(request.ConfirmationToken, ActionTokenPurposes.ExternalLinkConfirmation, httpContext.RequestAborted)
                .ConfigureAwait(false);

            if (consumed is null || string.IsNullOrWhiteSpace(consumed.MetadataJson))
                return Result.CreateBadRequest("Invalid, expired, or already-used external link confirmation token.").ToHttpResult();

            ExternalLinkTokenMetadata? metadata = JsonSerializer.Deserialize<ExternalLinkTokenMetadata>(consumed.MetadataJson);
            if (metadata is null || !string.Equals(metadata.Provider, provider, StringComparison.OrdinalIgnoreCase))
                return Result.CreateBadRequest("Confirmation token does not match the specified provider.").ToHttpResult();

            using IDisposable userScope = currentUserProvider.BeginScope(consumed.UserId, isSuperuser: false);
            UserExternalLoginEntity? existing = await repository
                .GetFirstOrDefaultAsync<UserExternalLoginEntity, UserExternalLoginFilter>(
                    new UserExternalLoginFilter
                    {
                        UserId = consumed.UserId,
                        Provider = metadata.Provider.ToLowerInvariant(),
                        ProviderSubjectId = metadata.SubjectId
                    },
                    cancellationToken: httpContext.RequestAborted)
                .ConfigureAwait(false);

            if (existing is null)
            {
                await repository.InsertAsync(new UserExternalLoginEntity
                {
                    UserId = consumed.UserId,
                    Provider = metadata.Provider.ToLowerInvariant(),
                    ProviderSubjectId = metadata.SubjectId,
                    ProviderEmail = metadata.ProviderEmail
                }, httpContext.RequestAborted).ConfigureAwait(false);
            }

            UserMfaSettingsEntity? mfa = await repository
                .GetFirstOrDefaultAsync<UserMfaSettingsEntity, UserMfaSettingsFilter>(
                    new UserMfaSettingsFilter { UserId = consumed.UserId, IsEnabled = true },
                    cancellationToken: httpContext.RequestAborted)
                .ConfigureAwait(false);

            AuthenticationToken token = mfa is not null && mfa.IsEnabled
                ? tokenService.GenerateMfaChallengeToken(consumed.UserId, companyId: null, companyRole: null)
                : tokenService.GenerateAccessToken(consumed.UserId, companyId: null, companyRole: null, mfaVerified: false);

            return Result.CreateSuccessOk(token).ToHttpResult();
        })
        .AllowAnonymous()
        .Produces<Result<AuthenticationToken>>(StatusCodes.Status200OK)
        .WithName("ExternalAuthConfirmLink")
        .WithSummary("Confirms linking an external identity to an existing account using a single-use token.");

        group.MapDelete("/{provider}/link", async (
            string provider,
            HttpContext httpContext,
            [FromServices] ICurrentUserProvider currentUserProvider,
            [FromServices] IRepository repository) =>
        {
            long? userId = currentUserProvider.GetCurrentUserId();
            if (userId is null)
                return Result.CreateUnauthorized("Authentication required.").ToHttpResult();

            UserEntity? user = await repository.GetAsync<UserEntity>(userId.Value, httpContext.RequestAborted).ConfigureAwait(false);
            if (user is null)
                return Result.CreateUnauthorized("User account not found.").ToHttpResult();

            List<UserExternalLoginEntity> logins = [];
            await foreach (UserExternalLoginEntity entry in repository.GetAsync<UserExternalLoginEntity, UserExternalLoginFilter>(
                new UserExternalLoginFilter { UserId = userId.Value },
                cancellationToken: httpContext.RequestAborted))
            {
                logins.Add(entry);
            }

            UserExternalLoginEntity? target = logins.FirstOrDefault(l => string.Equals(l.Provider, provider, StringComparison.OrdinalIgnoreCase));
            if (target is null)
                return Result.CreateNotFound($"No linked '{provider}' account was found.").ToHttpResult();

            bool hasPassword = !string.IsNullOrEmpty(user.PasswordHash);
            if (!hasPassword && logins.Count <= 1)
                return Result.CreateBadRequest("Cannot unlink the only authentication method on an account without a password.").ToHttpResult();

            await repository.DeleteAsync<UserExternalLoginEntity>(target.Id, httpContext.RequestAborted).ConfigureAwait(false);

            AuditLogEntity audit = new()
            {
                CompanyId = currentUserProvider.GetCurrentCompanyId(),
                UserId = userId.Value,
                Action = "external_unlink",
                EntityName = "user_external_logins",
                EntityId = target.Provider,
                IpAddress = httpContext.Connection.RemoteIpAddress?.ToString()
            };
            await repository.InsertAsync(audit, httpContext.RequestAborted).ConfigureAwait(false);

            return Result.CreateSuccessOk().ToHttpResult();
        })
        .RequireAuthorization()
        .Produces<Result>(StatusCodes.Status200OK)
        .WithName("ExternalAuthUnlink")
        .WithSummary("Unlinks an external identity provider from the authenticated user account.");

        return group;
    }

    private static async Task<ExternalCallbackRequest?> ReadCallbackRequestAsync(HttpContext httpContext)
    {
        if (httpContext.Request.HasFormContentType)
        {
            IFormCollection form = await httpContext.Request.ReadFormAsync(httpContext.RequestAborted).ConfigureAwait(false);
            string code = form["code"].ToString();
            string redirectUri = form["redirect_uri"].ToString();
            string? state = form.TryGetValue("state", out Microsoft.Extensions.Primitives.StringValues stateValues)
                ? stateValues.FirstOrDefault()
                : null;
            string? verifier = form.TryGetValue("code_verifier", out Microsoft.Extensions.Primitives.StringValues verifierValues)
                ? verifierValues.FirstOrDefault()
                : null;

            return new ExternalCallbackRequest(code, redirectUri, state, verifier);
        }

        return await httpContext.Request.ReadFromJsonAsync<ExternalCallbackRequest>(httpContext.RequestAborted).ConfigureAwait(false);
    }
}
