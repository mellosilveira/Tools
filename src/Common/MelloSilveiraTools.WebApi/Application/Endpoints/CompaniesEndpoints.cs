using MelloSilveiraTools.Core.ExtensionMethods;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Core.Services.Email;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.WebApi.Application.Services;
using MelloSilveiraTools.WebApi.Authentication;
using MelloSilveiraTools.WebApi.Authentication.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Security.Claims;
using System.Text.Json;

namespace MelloSilveiraTools.WebApi.Application.Endpoints;

/// <summary>
/// Request payload for creating a new multi-tenant company workspace.
/// </summary>
public sealed record CreateCompanyRequest
{
    /// <summary>Legal name of the company.</summary>
    public required string Name { get; init; }

    /// <summary>Optional trade name.</summary>
    public string? TradeName { get; init; }

    /// <summary>Company category matching <c>ck_companies_type</c>.</summary>
    public string Type { get; init; } = "escritorio_advocacia";

    /// <summary>Optional industry descriptor.</summary>
    public string? Industry { get; init; }

    /// <summary>Optional company description.</summary>
    public string? Description { get; init; }

    /// <summary>Optional tax or registration document.</summary>
    public string? Document { get; init; }

    /// <summary>Optional primary contact email.</summary>
    public string? Email { get; init; }

    /// <summary>Optional primary contact phone.</summary>
    public string? Phone { get; init; }

    /// <summary>Optional physical mailing address.</summary>
    public string? Address { get; init; }

    /// <summary>Optional logo asset URL.</summary>
    public string? LogoUrl { get; init; }

    /// <summary>Subscription plan identifier.</summary>
    public string Plan { get; init; } = "standard";

    /// <summary>Indicates whether members of this company must complete MFA verification.</summary>
    public bool RequireMfa { get; init; }
}

/// <summary>
/// Request payload for updating the currently active company workspace.
/// </summary>
public sealed record UpdateCompanyRequest
{
    /// <summary>Optional updated legal name.</summary>
    public string? Name { get; init; }

    /// <summary>Optional updated trade name.</summary>
    public string? TradeName { get; init; }

    /// <summary>Optional updated company category.</summary>
    public string? Type { get; init; }

    /// <summary>Optional updated industry descriptor.</summary>
    public string? Industry { get; init; }

    /// <summary>Optional updated description.</summary>
    public string? Description { get; init; }

    /// <summary>Optional updated registration document.</summary>
    public string? Document { get; init; }

    /// <summary>Optional updated contact email.</summary>
    public string? Email { get; init; }

    /// <summary>Optional updated contact phone.</summary>
    public string? Phone { get; init; }

    /// <summary>Optional updated physical address.</summary>
    public string? Address { get; init; }

    /// <summary>Optional updated logo URL.</summary>
    public string? LogoUrl { get; init; }

    /// <summary>Optional updated MFA enforcement flag.</summary>
    public bool? RequireMfa { get; init; }
}

/// <summary>
/// Request payload for switching the authenticated session's active company context.
/// </summary>
/// <param name="CompanyId">Target company identifier.</param>
public sealed record SwitchCompanyRequest(long CompanyId);

/// <summary>
/// Request payload for inviting a user to join the currently active company.
/// </summary>
/// <param name="Email">Target user email address.</param>
/// <param name="Role">Role matching <c>MembershipRoles</c>.</param>
/// <param name="AccessLevel">Coarse access level descriptor.</param>
public sealed record InviteMemberRequest(string Email, string Role, string AccessLevel);

/// <summary>
/// Request payload for updating a company membership's role, access level, or approval status.
/// </summary>
/// <param name="Role">Optional updated role matching <c>MembershipRoles</c>.</param>
/// <param name="AccessLevel">Optional updated access level descriptor.</param>
/// <param name="Status">Optional updated status matching <c>MembershipStatuses</c>.</param>
/// <param name="IsActive">Optional updated active flag.</param>
public sealed record UpdateMembershipRequest(string? Role = null, string? AccessLevel = null, string? Status = null, bool? IsActive = null);

/// <summary>
/// Summary DTO combining a user's membership and company metadata for <c>GET /api/v1/companies/mine</c>.
/// </summary>
/// <param name="Company">Company tenant metadata.</param>
/// <param name="MembershipId">Membership identifier.</param>
/// <param name="Role">Assigned company role.</param>
/// <param name="AccessLevel">Assigned access level.</param>
/// <param name="Status">Current membership lifecycle status.</param>
public sealed record UserCompanySummary(CompanyEntity Company, long MembershipId, string Role, string AccessLevel, string Status);

/// <summary>
/// Response payload returned after issuing a company invitation action token.
/// </summary>
/// <param name="MembershipId">Created or existing membership identifier.</param>
/// <param name="ExpiresAt">UTC expiration timestamp of the invite token.</param>
/// <param name="DevToken">Plaintext invite token emitted strictly in Development when email delivery is unconfigured.</param>
public sealed record InviteMemberResponse(long MembershipId, DateTimeOffset ExpiresAt, string? DevToken = null);

/// <summary>
/// Request payload for accepting a company invitation using a single-use <c>company_invite</c> token.
/// </summary>
/// <param name="Token">Single-use <c>company_invite</c> action token.</param>
public sealed record AcceptCompanyInviteRequest(string Token);

/// <summary>
/// Maps multi-tenant company workspace, switching, membership invitation, approval, and RBAC endpoints
/// under <c>/api/v1/companies</c>.
/// </summary>
public static class CompaniesEndpoints
{
    /// <summary>
    /// Maps all company management endpoints under <paramref name="pattern"/>.
    /// </summary>
    /// <param name="builder">Endpoint route builder.</param>
    /// <param name="pattern">Route prefix; defaults to <c>"/api/v1/companies"</c>.</param>
    /// <returns>The created <see cref="RouteGroupBuilder"/>.</returns>
    public static RouteGroupBuilder MapCompaniesEndpoints(
        this IEndpointRouteBuilder builder,
        string pattern = "/api/v1/companies")
    {
        RouteGroupBuilder group = builder.MapGroup(pattern).WithTags("Companies");

        group.MapGet("/mine", async (
            HttpContext httpContext,
            [FromServices] ICurrentUserProvider currentUserProvider,
            [FromServices] IRepository repository) =>
        {
            long? userId = currentUserProvider.GetCurrentUserId();
            if (userId is null)
                return Result.CreateUnauthorized("Authentication required.").ToHttpResult();

            List<UserCompanySummary> results = [];
            await foreach (CompanyMembershipEntity membership in repository.GetAsync<CompanyMembershipEntity, CompanyMembershipFilter>(
                new CompanyMembershipFilter { UserId = userId.Value, IsActive = true },
                cancellationToken: httpContext.RequestAborted))
            {
                CompanyEntity? company = await repository.GetAsync<CompanyEntity>(membership.CompanyId, httpContext.RequestAborted).ConfigureAwait(false);
                if (company is not null)
                {
                    results.Add(new UserCompanySummary(company, membership.Id, membership.Role, membership.AccessLevel, membership.Status));
                }
            }

            return Result.CreateSuccessOk(results).ToHttpResult();
        })
        .RequireAuthorization()
        .Produces<Result<List<UserCompanySummary>>>(StatusCodes.Status200OK)
        .WithName("CompaniesMine")
        .WithSummary("Lists all companies and memberships associated with the authenticated user.");

        group.MapGet("/current", async (
            HttpContext httpContext,
            [FromServices] ICurrentUserProvider currentUserProvider,
            [FromServices] IRepository repository) =>
        {
            long? companyId = currentUserProvider.GetCurrentCompanyId();
            if (companyId is null)
                return Result.CreateBadRequest("No active company context selected. Send X-Company-Id or call POST /api/v1/companies/switch.").ToHttpResult();

            CompanyEntity? company = await repository.GetAsync<CompanyEntity>(companyId.Value, httpContext.RequestAborted).ConfigureAwait(false);
            return company is null
                ? Result.CreateNotFound("Active company was not found.").ToHttpResult()
                : Result.CreateSuccessOk(company).ToHttpResult();
        })
        .RequireAuthorization(AuthorizationPolicies.CompanyMember)
        .Produces<Result<CompanyEntity>>(StatusCodes.Status200OK)
        .WithName("CompaniesCurrent")
        .WithSummary("Returns the currently active tenant company.");

        group.MapPost("/", async (
            HttpContext httpContext,
            [FromServices] ICurrentUserProvider currentUserProvider,
            [FromServices] ITenantProvisioningService provisioningService,
            [FromServices] IRepository repository,
            [FromBody] CreateCompanyRequest request) =>
        {
            long? userId = currentUserProvider.GetCurrentUserId();
            if (userId is null)
                return Result.CreateUnauthorized("Authentication required.").ToHttpResult();

            if (string.IsNullOrWhiteSpace(request.Name))
                return Result.CreateBadRequest("Company name is required.").ToHttpResult();

            long companyId = await provisioningService.CreateCompanyWithAdminAsync(
                userId.Value,
                request.Name.Trim(),
                request.TradeName?.Trim(),
                string.IsNullOrWhiteSpace(request.Type) ? "escritorio_advocacia" : request.Type.Trim(),
                request.Industry?.Trim(),
                request.Description?.Trim(),
                request.Document?.Trim(),
                request.Email?.Trim(),
                request.Phone?.Trim(),
                request.Address?.Trim(),
                request.LogoUrl?.Trim(),
                string.IsNullOrWhiteSpace(request.Plan) ? "standard" : request.Plan.Trim(),
                request.RequireMfa,
                httpContext.Connection.RemoteIpAddress?.ToString(),
                httpContext.RequestAborted).ConfigureAwait(false);

            using IDisposable companyScope = currentUserProvider.BeginScope(userId.Value, currentUserProvider.IsSuperuser(), companyId, MembershipRoles.Admin);
            CompanyEntity? created = await repository.GetAsync<CompanyEntity>(companyId, httpContext.RequestAborted).ConfigureAwait(false);
            return created is null
                ? Result.CreateSuccessCreated(companyId).ToHttpResult()
                : Result.CreateSuccessCreated(created).ToHttpResult();
        })
        .RequireAuthorization()
        .Produces<Result<CompanyEntity>>(StatusCodes.Status201Created)
        .WithName("CompaniesCreate")
        .WithSummary("Atomically creates a new company tenant and assigns the caller as an active admin.");

        group.MapPut("/current", async (
            HttpContext httpContext,
            [FromServices] ICurrentUserProvider currentUserProvider,
            [FromServices] IRepository repository,
            [FromBody] UpdateCompanyRequest request) =>
        {
            long? userId = currentUserProvider.GetCurrentUserId();
            long? companyId = currentUserProvider.GetCurrentCompanyId();
            if (userId is null || companyId is null)
                return Result.CreateBadRequest("Active company context is required.").ToHttpResult();

            CompanyEntity? existing = await repository.GetAsync<CompanyEntity>(companyId.Value, httpContext.RequestAborted).ConfigureAwait(false);
            if (existing is null)
                return Result.CreateNotFound("Active company was not found.").ToHttpResult();

            CompanyEntity updated = existing with
            {
                Name = string.IsNullOrWhiteSpace(request.Name) ? existing.Name : request.Name.Trim(),
                TradeName = request.TradeName ?? existing.TradeName,
                Type = string.IsNullOrWhiteSpace(request.Type) ? existing.Type : request.Type.Trim(),
                Industry = request.Industry ?? existing.Industry,
                Description = request.Description ?? existing.Description,
                Document = request.Document ?? existing.Document,
                Email = request.Email ?? existing.Email,
                Phone = request.Phone ?? existing.Phone,
                Address = request.Address ?? existing.Address,
                LogoUrl = request.LogoUrl ?? existing.LogoUrl,
                RequireMfa = request.RequireMfa ?? existing.RequireMfa
            };

            await repository.TryUpdateAsync(updated, httpContext.RequestAborted).ConfigureAwait(false);

            await repository.InsertAsync(new AuditLogEntity
            {
                CompanyId = companyId.Value,
                UserId = userId.Value,
                Action = "update",
                EntityName = "companies",
                EntityId = companyId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                DetailsJson = JsonSerializer.Serialize(new { updated.Name, updated.RequireMfa }),
                IpAddress = httpContext.Connection.RemoteIpAddress?.ToString()
            }, httpContext.RequestAborted).ConfigureAwait(false);

            return Result.CreateSuccessOk(updated).ToHttpResult();
        })
        .RequireAuthorization(AuthorizationPolicies.CompanyAdmin)
        .Produces<Result<CompanyEntity>>(StatusCodes.Status200OK)
        .WithName("CompaniesUpdateCurrent")
        .WithSummary("Updates the active tenant company profile including require_mfa enforcement.");

        group.MapPost("/switch", async (
            HttpContext httpContext,
            [FromServices] ICurrentUserProvider currentUserProvider,
            [FromServices] IRepository repository,
            [FromServices] IAuthenticationTokenService tokenService,
            [FromBody] SwitchCompanyRequest request) =>
        {
            long? userId = currentUserProvider.GetCurrentUserId();
            if (userId is null)
                return Result.CreateUnauthorized("Authentication required.").ToHttpResult();

            if (request.CompanyId <= 0L)
                return Result.CreateBadRequest("A positive CompanyId is required.").ToHttpResult();

            bool isSuperuser = currentUserProvider.IsSuperuser();
            using IDisposable lookupScope = currentUserProvider.BeginScope(userId.Value, isSuperuser, request.CompanyId, null);

            CompanyEntity? company = await repository.GetAsync<CompanyEntity>(request.CompanyId, httpContext.RequestAborted).ConfigureAwait(false);
            if (company is null || !company.IsActive)
                return Result.CreateNotFound("Target company not found or inactive.").ToHttpResult();

            CompanyMembershipEntity? membership = await repository
                .GetFirstOrDefaultAsync<CompanyMembershipEntity, CompanyMembershipFilter>(
                    new CompanyMembershipFilter
                    {
                        CompanyId = request.CompanyId,
                        UserId = userId.Value,
                        IsActive = true,
                        Status = MembershipStatuses.Active
                    },
                    cancellationToken: httpContext.RequestAborted)
                .ConfigureAwait(false);

            if (membership is null && !isSuperuser)
                return Result.CreateForbidden("Caller does not have an active membership in the requested company.").ToHttpResult();

            string? mfaClaim = httpContext.User.FindFirstValue(AuthClaimNames.MfaVerified);
            bool mfaVerified = string.Equals(mfaClaim, "true", StringComparison.OrdinalIgnoreCase);

            AuthenticationToken refreshed = tokenService.GenerateAccessToken(userId.Value, request.CompanyId, membership?.Role, mfaVerified);
            return Result.CreateSuccessOk(refreshed).ToHttpResult();
        })
        .RequireAuthorization()
        .Produces<Result<AuthenticationToken>>(StatusCodes.Status200OK)
        .WithName("CompaniesSwitch")
        .WithSummary("Issues a refreshed JWE access token scoped to the selected company tenant.");

        group.MapGet("/members", async (
            HttpContext httpContext,
            [FromServices] ICurrentUserProvider currentUserProvider,
            [FromServices] IRepository repository) =>
        {
            long? companyId = currentUserProvider.GetCurrentCompanyId();
            if (companyId is null)
                return Result.CreateBadRequest("Active company context is required.").ToHttpResult();

            List<CompanyMembershipEntity> members = [];
            await foreach (CompanyMembershipEntity entry in repository.GetAsync<CompanyMembershipEntity, CompanyMembershipFilter>(
                new CompanyMembershipFilter { CompanyId = companyId.Value },
                cancellationToken: httpContext.RequestAborted))
            {
                members.Add(entry);
            }

            return Result.CreateSuccessOk(members).ToHttpResult();
        })
        .RequireAuthorization(AuthorizationPolicies.CompanyStaff)
        .Produces<Result<List<CompanyMembershipEntity>>>(StatusCodes.Status200OK)
        .WithName("CompaniesMembers")
        .WithSummary("Lists all memberships in the active company (staff roles and superusers only).");

        group.MapGet("/pending-approvals", async (
            HttpContext httpContext,
            [FromServices] ICurrentUserProvider currentUserProvider,
            [FromServices] IRepository repository) =>
        {
            long? companyId = currentUserProvider.GetCurrentCompanyId();
            if (companyId is null)
                return Result.CreateBadRequest("Active company context is required.").ToHttpResult();

            List<CompanyMembershipEntity> pending = [];
            await foreach (CompanyMembershipEntity entry in repository.GetAsync<CompanyMembershipEntity, CompanyMembershipFilter>(
                new CompanyMembershipFilter { CompanyId = companyId.Value, Status = MembershipStatuses.PendingApproval },
                cancellationToken: httpContext.RequestAborted))
            {
                pending.Add(entry);
            }

            return Result.CreateSuccessOk(pending).ToHttpResult();
        })
        .RequireAuthorization(AuthorizationPolicies.CompanyAdmin)
        .Produces<Result<List<CompanyMembershipEntity>>>(StatusCodes.Status200OK)
        .WithName("CompaniesPendingApprovals")
        .WithSummary("Lists memberships awaiting approval inside the active company.");

        group.MapPost("/members/invite", async (
            HttpContext httpContext,
            [FromServices] ICurrentUserProvider currentUserProvider,
            [FromServices] IRepository repository,
            [FromServices] IActionTokenService actionTokenService,
            [FromServices] IHostEnvironment environment,
            [FromServices] ILoggerFactory loggerFactory,
            [FromBody] InviteMemberRequest request) =>
        {
            long? actorId = currentUserProvider.GetCurrentUserId();
            long? companyId = currentUserProvider.GetCurrentCompanyId();
            if (actorId is null || companyId is null)
                return Result.CreateBadRequest("Active company context is required.").ToHttpResult();

            if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Role) || string.IsNullOrWhiteSpace(request.AccessLevel))
                return Result.CreateBadRequest("Email, role, and access level are required.").ToHttpResult();

            string normalizedEmail = request.Email.Trim().ToLowerInvariant();
            UserEntity? targetUser = await repository
                .GetFirstOrDefaultAsync<UserEntity, UserFilter>(
                    new UserFilter { Email = normalizedEmail },
                    cancellationToken: httpContext.RequestAborted)
                .ConfigureAwait(false);

            if (targetUser is null)
                return Result.CreateNotFound("No registered user was found with the supplied email address.").ToHttpResult();

            CompanyMembershipEntity? existingMembership = await repository
                .GetFirstOrDefaultAsync<CompanyMembershipEntity, CompanyMembershipFilter>(
                    new CompanyMembershipFilter { CompanyId = companyId.Value, UserId = targetUser.Id },
                    cancellationToken: httpContext.RequestAborted)
                .ConfigureAwait(false);

            long membershipId;
            if (existingMembership is null)
            {
                CompanyMembershipEntity newMembership = new()
                {
                    CompanyId = companyId.Value,
                    UserId = targetUser.Id,
                    Role = request.Role.Trim().ToLowerInvariant(),
                    AccessLevel = request.AccessLevel.Trim().ToLowerInvariant(),
                    Status = MembershipStatuses.PendingApproval,
                    IsActive = true
                };
                membershipId = await repository.InsertAsync(newMembership, httpContext.RequestAborted).ConfigureAwait(false);
            }
            else
            {
                membershipId = existingMembership.Id;
            }

            string metadataJson = JsonSerializer.Serialize(new { membershipId, role = request.Role, email = normalizedEmail });
            IssuedActionToken inviteToken = await actionTokenService
                .IssueAsync(targetUser.Id, ActionTokenPurposes.CompanyInvite, companyId.Value, metadataJson, httpContext.RequestAborted)
                .ConfigureAwait(false);

            IEmailService? emailService = httpContext.RequestServices.GetService<IEmailService>();
            bool emailSent = false;
            if (emailService is not null)
            {
                try
                {
                    emailSent = await emailService.SendAsync(
                        normalizedEmail,
                        "Company Workspace Invitation",
                        $"You have been invited to join company #{companyId.Value}. Token (valid 7 days): <code>{inviteToken.PlaintextToken}</code>",
                        isBodyHtml: true).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    ILogger logger = loggerFactory.CreateLogger("CompaniesEndpoints");
                    logger.LogWarning(ex, "Failed to send company invite email for company {CompanyId} user {UserId}.", companyId.Value, targetUser.Id);
                }
            }

            await repository.InsertAsync(new AuditLogEntity
            {
                CompanyId = companyId.Value,
                UserId = actorId.Value,
                Action = "invite_member",
                EntityName = "company_memberships",
                EntityId = membershipId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                DetailsJson = metadataJson,
                IpAddress = httpContext.Connection.RemoteIpAddress?.ToString()
            }, httpContext.RequestAborted).ConfigureAwait(false);

            string? devToken = !emailSent && environment.IsDevelopment() ? inviteToken.PlaintextToken : null;
            return Result.CreateSuccessOk(new InviteMemberResponse(membershipId, inviteToken.ExpiresAt, devToken)).ToHttpResult();
        })
        .RequireAuthorization(AuthorizationPolicies.CompanyAdmin)
        .Produces<Result<InviteMemberResponse>>(StatusCodes.Status200OK)
        .WithName("CompaniesInviteMember")
        .WithSummary("Creates a pending membership and single-use company_invite action token (7d TTL).");

        group.MapPut("/members/{membershipId:long}", async (
            long membershipId,
            HttpContext httpContext,
            [FromServices] ICurrentUserProvider currentUserProvider,
            [FromServices] IRepository repository,
            [FromBody] UpdateMembershipRequest request) =>
        {
            long? actorId = currentUserProvider.GetCurrentUserId();
            long? companyId = currentUserProvider.GetCurrentCompanyId();
            if (actorId is null || companyId is null)
                return Result.CreateBadRequest("Active company context is required.").ToHttpResult();

            CompanyMembershipEntity? existing = await repository.GetAsync<CompanyMembershipEntity>(membershipId, httpContext.RequestAborted).ConfigureAwait(false);
            if (existing is null || existing.CompanyId != companyId.Value)
                return Result.CreateNotFound("Membership not found in the active company.").ToHttpResult();

            CompanyMembershipEntity updated = existing with
            {
                Role = string.IsNullOrWhiteSpace(request.Role) ? existing.Role : request.Role.Trim().ToLowerInvariant(),
                AccessLevel = string.IsNullOrWhiteSpace(request.AccessLevel) ? existing.AccessLevel : request.AccessLevel.Trim().ToLowerInvariant(),
                Status = string.IsNullOrWhiteSpace(request.Status) ? existing.Status : request.Status.Trim().ToLowerInvariant(),
                IsActive = request.IsActive ?? existing.IsActive
            };

            await repository.TryUpdateAsync(updated, httpContext.RequestAborted).ConfigureAwait(false);

            await repository.InsertAsync(new AuditLogEntity
            {
                CompanyId = companyId.Value,
                UserId = actorId.Value,
                Action = "update_membership",
                EntityName = "company_memberships",
                EntityId = membershipId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                DetailsJson = JsonSerializer.Serialize(new { updated.Role, updated.AccessLevel, updated.Status, updated.IsActive }),
                IpAddress = httpContext.Connection.RemoteIpAddress?.ToString()
            }, httpContext.RequestAborted).ConfigureAwait(false);

            return Result.CreateSuccessOk(updated).ToHttpResult();
        })
        .RequireAuthorization(AuthorizationPolicies.CompanyAdmin)
        .Produces<Result<CompanyMembershipEntity>>(StatusCodes.Status200OK)
        .WithName("CompaniesUpdateMembership")
        .WithSummary("Approves, suspends, or updates role/access level for a membership in the active company.");

        group.MapPost("/invites/accept", async (
            HttpContext httpContext,
            [FromServices] ICurrentUserProvider currentUserProvider,
            [FromServices] IActionTokenService actionTokenService,
            [FromServices] IRepository repository,
            [FromBody] AcceptCompanyInviteRequest request) =>
        {
            long? callerUserId = currentUserProvider.GetCurrentUserId();
            if (callerUserId is null)
                return Result.CreateUnauthorized("Authentication required.").ToHttpResult();

            if (string.IsNullOrWhiteSpace(request.Token))
                return Result.CreateBadRequest("Invitation token is required.").ToHttpResult();

            UserActionTokenEntity? consumed = await actionTokenService
                .ConsumeAsync(request.Token, ActionTokenPurposes.CompanyInvite, httpContext.RequestAborted)
                .ConfigureAwait(false);

            if (consumed is null || !consumed.CompanyId.HasValue)
                return Result.CreateBadRequest("Invalid, expired, or already-used company invitation token.").ToHttpResult();

            if (consumed.UserId != callerUserId.Value)
                return Result.CreateForbidden("This invitation token belongs to another user account.").ToHttpResult();

            long targetCompanyId = consumed.CompanyId.Value;
            using IDisposable userScope = currentUserProvider.BeginScope(consumed.UserId, currentUserProvider.IsSuperuser(), targetCompanyId, null);

            CompanyMembershipEntity? membership = await repository
                .GetFirstOrDefaultAsync<CompanyMembershipEntity, CompanyMembershipFilter>(
                    new CompanyMembershipFilter { CompanyId = targetCompanyId, UserId = consumed.UserId },
                    cancellationToken: httpContext.RequestAborted)
                .ConfigureAwait(false);

            if (membership is null)
                return Result.CreateNotFound("No pending membership was found for this invitation.").ToHttpResult();

            CompanyMembershipEntity activated = membership with
            {
                Status = MembershipStatuses.Active,
                IsActive = true
            };

            bool updated = await repository.TryUpdateAsync(activated, httpContext.RequestAborted).ConfigureAwait(false);
            if (!updated)
                return Result.CreateError(StatusCode.UnknownError, "Failed to activate company membership.").ToHttpResult();

            await repository.InsertAsync(new AuditLogEntity
            {
                CompanyId = targetCompanyId,
                UserId = consumed.UserId,
                Action = "accept_invite",
                EntityName = "company_memberships",
                EntityId = activated.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                DetailsJson = JsonSerializer.Serialize(new { companyId = targetCompanyId, membershipId = activated.Id, role = activated.Role }),
                IpAddress = httpContext.Connection.RemoteIpAddress?.ToString()
            }, httpContext.RequestAborted).ConfigureAwait(false);

            return Result.CreateSuccessOk(activated).ToHttpResult();
        })
        .RequireAuthorization()
        .Produces<Result<CompanyMembershipEntity>>(StatusCodes.Status200OK)
        .WithName("CompaniesAcceptInvite")
        .WithSummary("Consumes a single-use company_invite token, activates membership, and records an audit log.");

        return group;
    }
}
