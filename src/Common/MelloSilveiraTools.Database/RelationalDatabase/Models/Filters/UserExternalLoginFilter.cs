using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;

namespace MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;

/// <summary>
/// Filter model used to query <see cref="UserExternalLoginEntity"/> records in the <c>user_external_logins</c> table.
/// </summary>
[Filter(typeof(UserExternalLoginEntity))]
public record UserExternalLoginFilter : FilterBase
{
    /// <summary>
    /// Optional local user identifier filter.
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public long? UserId { get; init; }

    /// <summary>
    /// Optional external provider filter (see <see cref="ExternalAuthProviders"/>).
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Provider { get; init; }

    /// <summary>
    /// Optional external provider subject identifier filter.
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public string? ProviderSubjectId { get; init; }
}
