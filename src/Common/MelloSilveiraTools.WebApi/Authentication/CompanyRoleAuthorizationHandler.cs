using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using Microsoft.AspNetCore.Authorization;

namespace MelloSilveiraTools.WebApi.Authentication;

/// <summary>
/// Authorization requirement satisfied when the caller holds an eligible role inside the active
/// company tenant context (or is a live database-verified superuser).
/// </summary>
/// <param name="allowedRoles">Exact role names permitted when non-empty.</param>
/// <param name="allowAnyExceptClient">When <see langword="true"/>, permits any active company role other than <see cref="MembershipRoles.Cliente"/>.</param>
/// <param name="allowAnyMember">When <see langword="true"/>, permits any active company membership role.</param>
public sealed class CompanyRoleRequirement(
    IReadOnlyCollection<string> allowedRoles,
    bool allowAnyExceptClient = false,
    bool allowAnyMember = false) : IAuthorizationRequirement
{
    /// <summary>
    /// Gets the explicit role names permitted by this requirement.
    /// </summary>
    public IReadOnlyCollection<string> AllowedRoles { get; } = allowedRoles;

    /// <summary>
    /// Gets whether any non-client internal staff role satisfies this requirement.
    /// </summary>
    public bool AllowAnyExceptClient { get; } = allowAnyExceptClient;

    /// <summary>
    /// Gets whether any active company membership satisfies this requirement.
    /// </summary>
    public bool AllowAnyMember { get; } = allowAnyMember;
}

/// <summary>
/// Evaluates <see cref="CompanyRoleRequirement"/> against the live <see cref="ICurrentUserProvider"/> scope
/// populated from PostgreSQL by <c>UserContextMiddleware</c>.
/// </summary>
/// <param name="currentUserProvider">Provider holding the live user and active company scope.</param>
public sealed class CompanyRoleAuthorizationHandler(ICurrentUserProvider currentUserProvider) : AuthorizationHandler<CompanyRoleRequirement>
{
    /// <inheritdoc/>
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, CompanyRoleRequirement requirement)
    {
        if (currentUserProvider.IsSuperuser())
        {
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        long? companyId = currentUserProvider.GetCurrentCompanyId();
        string? role = currentUserProvider.GetCurrentCompanyRole();
        if (companyId is null || string.IsNullOrWhiteSpace(role))
            return Task.CompletedTask;

        bool allowed = requirement.AllowAnyMember
            || (requirement.AllowAnyExceptClient && !string.Equals(role, MembershipRoles.Cliente, StringComparison.OrdinalIgnoreCase))
            || requirement.AllowedRoles.Contains(role, StringComparer.OrdinalIgnoreCase);

        if (allowed)
            context.Succeed(requirement);

        return Task.CompletedTask;
    }
}
