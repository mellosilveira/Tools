using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;

namespace MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;

/// <summary>
/// Filter model used to query <see cref="UserMfaSettingsEntity"/> records in the <c>user_mfa_settings</c> table.
/// </summary>
[Filter(typeof(UserMfaSettingsEntity))]
public record UserMfaSettingsFilter : FilterBase
{
    /// <summary>
    /// Optional user identifier filter.
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public long? UserId { get; init; }

    /// <summary>
    /// Optional MFA enrollment enabled flag filter.
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? IsEnabled { get; init; }
}
