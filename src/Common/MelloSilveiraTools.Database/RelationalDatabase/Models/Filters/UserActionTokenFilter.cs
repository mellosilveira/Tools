using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;

namespace MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;

/// <summary>
/// Filter model used to query <see cref="UserActionTokenEntity"/> records in the <c>user_action_tokens</c> table.
/// </summary>
[Filter(typeof(UserActionTokenEntity))]
public record UserActionTokenFilter : FilterBase
{
    /// <summary>
    /// Optional user identifier filter.
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public long? UserId { get; init; }

    /// <summary>
    /// Optional company tenant identifier filter.
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>
    /// Optional exact SHA-256 token hash filter.
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public string? TokenHash { get; init; }

    /// <summary>
    /// Optional token purpose filter (see <see cref="ActionTokenPurposes"/>).
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Purpose { get; init; }
}
