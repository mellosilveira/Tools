using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;

namespace MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;

/// <summary>
/// Filter model used to query <see cref="CompanyMembershipEntity"/> records in the <c>company_memberships</c> table.
/// </summary>
[Filter(typeof(CompanyMembershipEntity))]
public record CompanyMembershipFilter : FilterBase
{
    /// <summary>
    /// Optional company tenant identifier filter.
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>
    /// Optional user identifier filter.
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public long? UserId { get; init; }

    /// <summary>
    /// Optional tenant role filter (see <see cref="MembershipRoles"/>).
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Role { get; init; }

    /// <summary>
    /// Optional membership status filter (see <see cref="MembershipStatuses"/>).
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Status { get; init; }

    /// <summary>
    /// Optional active status filter.
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? IsActive { get; init; }
}
