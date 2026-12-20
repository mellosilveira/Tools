using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.WebApi.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.IdentityModel.JsonWebTokens;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json;

namespace MelloSilveiraTools.WebApi.Application.Middlewares;

/// <summary>
/// Resolves the authenticated HTTP <see cref="HttpContext.User"/> identifier and active company tenant
/// against PostgreSQL, establishing the live <see cref="ICurrentUserProvider"/> scope so Row-Level Security (RLS),
/// RBAC policies, and company MFA enforcement always reflect current database state.
/// </summary>
/// <param name="next">Next middleware delegate in the ASP.NET Core pipeline.</param>
public sealed class UserContextMiddleware(RequestDelegate next)
{
    /// <summary>
    /// HTTP request header allowing callers to select an active company tenant for the request.
    /// </summary>
    public const string CompanyIdHeaderName = "X-Company-Id";

    /// <summary>
    /// Verifies the authenticated user (when present) and optional company membership against
    /// <paramref name="repository"/>, enforces <c>companies.require_mfa</c>, and establishes the active
    /// <paramref name="currentUserProvider"/> scope before invoking the next middleware.
    /// </summary>
    /// <param name="context">Current HTTP context.</param>
    /// <param name="currentUserProvider">Provider holding the active user and company scope for the execution flow.</param>
    /// <param name="repository">Repository used to verify active account, superuser status, company status, and membership.</param>
    public async Task InvokeAsync(HttpContext context, ICurrentUserProvider currentUserProvider, IRepository repository)
    {
        if (!TryExtractUserId(context.User, out long parsedUserId))
        {
            using IDisposable anonymousScope = currentUserProvider.BeginScope(null, isSuperuser: false);
            await next(context).ConfigureAwait(false);
            return;
        }

        string? purpose = context.User.FindFirstValue(AuthClaimNames.Purpose);
        if (string.Equals(purpose, AuthClaimNames.PurposeMfaChallenge, StringComparison.Ordinal))
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity());
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        UserEntity? user = await repository.GetAsync<UserEntity>(parsedUserId, context.RequestAborted).ConfigureAwait(false);
        bool isUserEligible = user is not null
            && user.IsActive
            && string.Equals(user.Status, UserStatuses.Active, StringComparison.Ordinal);

        if (!isUserEligible || user is null)
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity());
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        long? candidateCompanyId = ResolveCandidateCompanyId(context);
        long? activeCompanyId = null;
        string? activeCompanyRole = null;
        bool companyRequiresMfa = false;

        if (candidateCompanyId.HasValue)
        {
            using IDisposable lookupScope = currentUserProvider.BeginScope(user.Id, user.IsSuperuser, candidateCompanyId.Value, null);
            CompanyEntity? company = await repository.GetAsync<CompanyEntity>(candidateCompanyId.Value, context.RequestAborted).ConfigureAwait(false);
            bool companyActive = company is not null && company.IsActive;

            if (companyActive && company is not null)
            {
                if (user.IsSuperuser)
                {
                    CompanyMembershipEntity? membership = await repository
                        .GetFirstOrDefaultAsync<CompanyMembershipEntity, CompanyMembershipFilter>(
                            new CompanyMembershipFilter
                            {
                                CompanyId = company.Id,
                                UserId = user.Id,
                                IsActive = true,
                                Status = MembershipStatuses.Active
                            },
                            cancellationToken: context.RequestAborted)
                        .ConfigureAwait(false);

                    activeCompanyId = company.Id;
                    activeCompanyRole = membership?.Role;
                    companyRequiresMfa = company.RequireMfa;
                }
                else
                {
                    CompanyMembershipEntity? membership = await repository
                        .GetFirstOrDefaultAsync<CompanyMembershipEntity, CompanyMembershipFilter>(
                            new CompanyMembershipFilter
                            {
                                CompanyId = company.Id,
                                UserId = user.Id,
                                IsActive = true,
                                Status = MembershipStatuses.Active
                            },
                            cancellationToken: context.RequestAborted)
                        .ConfigureAwait(false);

                    if (membership is not null)
                    {
                        activeCompanyId = company.Id;
                        activeCompanyRole = membership.Role;
                        companyRequiresMfa = company.RequireMfa;
                    }
                }
            }
        }

        if (companyRequiresMfa && !IsMfaExemptPath(context.Request))
        {
            string? mfaVerifiedClaim = context.User.FindFirstValue(AuthClaimNames.MfaVerified);
            bool mfaVerified = string.Equals(mfaVerifiedClaim, "true", StringComparison.OrdinalIgnoreCase);
            if (!mfaVerified)
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json";
                string payload = JsonSerializer.Serialize(new
                {
                    success = false,
                    statusCode = StatusCodes.Status403Forbidden,
                    errorCode = "mfa_required",
                    messages = new[] { "Multi-factor authentication (MFA) is required for the active company." }
                });
                await context.Response.WriteAsync(payload, context.RequestAborted).ConfigureAwait(false);
                return;
            }
        }

        using IDisposable userScope = currentUserProvider.BeginScope(user.Id, user.IsSuperuser, activeCompanyId, activeCompanyRole);
        await next(context).ConfigureAwait(false);
    }

    /// <summary>
    /// Attempts to extract a positive numeric user identifier from the <c>sub</c> or
    /// <see cref="ClaimTypes.NameIdentifier"/> claim of the supplied <paramref name="principal"/>.
    /// </summary>
    /// <param name="principal">Authenticated claims principal, if any.</param>
    /// <param name="userId">Extracted user identifier when parsing succeeds.</param>
    /// <returns><see langword="true"/> when a positive user identifier was extracted; otherwise <see langword="false"/>.</returns>
    public bool TryExtractUserId(ClaimsPrincipal? principal, out long userId)
    {
        userId = 0L;
        if (principal?.Identity?.IsAuthenticated != true)
            return false;

        string? rawValue = principal.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return !string.IsNullOrWhiteSpace(rawValue)
            && long.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out userId)
            && userId > 0L;
    }

    private static long? ResolveCandidateCompanyId(HttpContext context)
    {
        if (context.Request.Headers.TryGetValue(CompanyIdHeaderName, out Microsoft.Extensions.Primitives.StringValues headerValues))
        {
            string? headerValue = headerValues.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(headerValue)
                && long.TryParse(headerValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out long headerCompanyId)
                && headerCompanyId > 0L)
            {
                return headerCompanyId;
            }
        }

        string? claimValue = context.User.FindFirstValue(AuthClaimNames.CompanyId);
        if (!string.IsNullOrWhiteSpace(claimValue)
            && long.TryParse(claimValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out long claimCompanyId)
            && claimCompanyId > 0L)
        {
            return claimCompanyId;
        }

        return null;
    }

    private static bool IsMfaExemptPath(HttpRequest request)
    {
        string value = request.Path.Value ?? string.Empty;
        if (value.StartsWith("/api/v1/auth", StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("/api/health", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string normalizedPath = value.TrimEnd('/');
        if (HttpMethods.IsGet(request.Method)
            && string.Equals(normalizedPath, "/api/v1/companies/mine", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (HttpMethods.IsPost(request.Method)
            && string.Equals(normalizedPath, "/api/v1/companies/switch", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }
}
