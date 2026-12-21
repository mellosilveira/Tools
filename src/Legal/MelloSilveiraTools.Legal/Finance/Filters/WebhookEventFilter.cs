using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Finance.Entities;

namespace MelloSilveiraTools.Legal.Finance.Filters;

/// <summary>
/// Filter model used to query <see cref="WebhookEventEntity"/> records in the <c>webhook_events</c> table.
/// </summary>
[Filter(typeof(WebhookEventEntity))]
public record WebhookEventFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional webhook provider filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Provider { get; init; }

    /// <summary>Optional external event identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? ExternalEventId { get; init; }

    /// <summary>Optional event type filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? EventType { get; init; }

    /// <summary>Optional processing status filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Status { get; init; }
}
