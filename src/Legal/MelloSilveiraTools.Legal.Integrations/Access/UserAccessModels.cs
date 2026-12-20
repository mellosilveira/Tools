using MelloSilveiraTools.Database.RelationalDatabase.Models;

namespace MelloSilveiraTools.Legal.Integrations.Access;

/// <summary>
/// Canonical tenant role and confidentiality-level constants enforced by <c>IUserAccessService</c>.
/// </summary>
public static class UserAccessConstants
{
    /// <summary>Allowed tenant roles matching <c>ck_company_memberships_role</c>.</summary>
    public static readonly string[] ValidRoles =
    [
        MembershipRoles.Admin,
        MembershipRoles.Socio,
        MembershipRoles.Advogado,
        MembershipRoles.Estagiario,
        MembershipRoles.Financeiro,
        MembershipRoles.Secretaria,
        MembershipRoles.Cliente,
        MembershipRoles.AdminEstudos,
        MembershipRoles.Estudante
    ];

    /// <summary>Allowed membership statuses matching <c>ck_company_memberships_status</c>.</summary>
    public static readonly string[] ValidStatuses =
    [
        MembershipStatuses.PendingApproval,
        MembershipStatuses.Active,
        MembershipStatuses.Suspended
    ];

    /// <summary>Allowed confidentiality tiers.</summary>
    public static readonly string[] ValidConfidentialityLevels =
    [
        "público",
        "interno",
        "confidencial",
        "restrito"
    ];
}

/// <summary>
/// Request payload for transactionally updating a user's company membership, confidentiality levels,
/// optional <c>ClientPortal</c> client link, and audit trail.
/// </summary>
public sealed record SetUserAccessRequest
{
    /// <summary>Target company tenant identifier.</summary>
    public required long CompanyId { get; init; }

    /// <summary>Target user identifier.</summary>
    public required long UserId { get; init; }

    /// <summary>Optional tenant role matching <see cref="UserAccessConstants.ValidRoles"/>.</summary>
    public string? Role { get; init; }

    /// <summary>Optional coarse access level descriptor stored on <c>company_memberships.access_level</c>.</summary>
    public string? AccessLevel { get; init; }

    /// <summary>Optional fine-grained JSON permissions override stored on <c>company_memberships.permissions_json</c>.</summary>
    public string? PermissionsJson { get; init; }

    /// <summary>Optional membership lifecycle status matching <see cref="UserAccessConstants.ValidStatuses"/>.</summary>
    public string? Status { get; init; }

    /// <summary>Optional active flag for <c>company_memberships.is_active</c>.</summary>
    public bool? IsActive { get; init; }

    /// <summary>Optional confidentiality levels persisted to <c>user_access_levels.access_levels_json</c>.</summary>
    public IReadOnlyList<string>? AllowedLevels { get; init; }

    /// <summary>Optional administrative notes saved on <c>user_access_levels.notes</c>.</summary>
    public string? Notes { get; init; }

    /// <summary>
    /// Optional client identifier (<c>clients.id</c>) to link for <c>ClientPortal</c> access.
    /// Supply <c>0</c> to unlink any client previously linked to <see cref="UserId"/> in this company.
    /// </summary>
    public long? LinkedClientId { get; init; }

    /// <summary>Optional originating client IP address recorded in <c>audit_logs.ip_address</c>.</summary>
    public string? IpAddress { get; init; }
}

/// <summary>
/// Updated membership and access snapshot returned by <c>IUserAccessService.SetUserAccessAsync</c>.
/// </summary>
public sealed record SetUserAccessResponse(
    long MembershipId,
    long CompanyId,
    long UserId,
    string Role,
    string AccessLevel,
    string? PermissionsJson,
    string Status,
    bool IsActive,
    IReadOnlyList<string>? AllowedLevels,
    long? LinkedClientId);
