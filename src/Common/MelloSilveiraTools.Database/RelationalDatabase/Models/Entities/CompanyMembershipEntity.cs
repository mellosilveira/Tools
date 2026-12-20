using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;

/// <summary>
/// Represents an N:M user-to-company membership persisted in the <c>company_memberships</c> table.
/// </summary>
[Table("company_memberships")]
public record CompanyMembershipEntity : EntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="CompanyMembershipEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public CompanyMembershipEntity()
    {
        Role = string.Empty;
        AccessLevel = string.Empty;
    }

    /// <summary>
    /// Identifier of the associated company tenant (<c>companies.id</c>).
    /// </summary>
    [Column]
    public long CompanyId { get; init; }

    /// <summary>
    /// Identifier of the member user (<c>users.id</c>).
    /// </summary>
    [Column]
    public long UserId { get; init; }

    /// <summary>
    /// Tenant role matching <see cref="MembershipRoles"/>.
    /// </summary>
    [Column]
    public required string Role { get; init; }

    /// <summary>
    /// Coarse access-level descriptor for the membership.
    /// </summary>
    [Column]
    public required string AccessLevel { get; init; }

    /// <summary>
    /// Optional serialized JSON payload carrying fine-grained permission overrides.
    /// </summary>
    [Column]
    public string? PermissionsJson { get; init; }

    /// <summary>
    /// Membership lifecycle status matching <see cref="MembershipStatuses"/>
    /// (defaults to <see cref="MembershipStatuses.PendingApproval"/>).
    /// </summary>
    [Column]
    public string Status { get; init; } = MembershipStatuses.PendingApproval;

    /// <summary>
    /// Indicates whether the membership record is active.
    /// </summary>
    [Column]
    public bool IsActive { get; init; } = true;
}
