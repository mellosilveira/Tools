using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Entities;

namespace MelloSilveiraTools.Legal.Filters;

/// <summary>
/// Filter model used to query <see cref="IntegrationSettingEntity"/> records in the <c>integration_settings</c> table.
/// </summary>
[Filter(typeof(IntegrationSettingEntity))]
public record IntegrationSettingFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }
}
