using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Entities;

namespace MelloSilveiraTools.Legal.Filters;

/// <summary>
/// Filter model used to query <see cref="AiProviderConfigEntity"/> records in the <c>ai_provider_configs</c> table.
/// </summary>
[Filter(typeof(AiProviderConfigEntity))]
public record AiProviderConfigFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional provider identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Provider { get; init; }

    /// <summary>Optional active status filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? Active { get; init; }
}
