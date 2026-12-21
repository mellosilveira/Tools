using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;

namespace MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;

/// <summary>
/// Filter model used to query <see cref="AuditLogEntity"/> records in the <c>audit_logs</c> table.
/// </summary>
[Filter(typeof(AuditLogEntity))]
public record AuditLogFilter : FilterBase
{
    /// <summary>
    /// Optional company tenant identifier filter.
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>
    /// Optional acting user identifier filter.
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public long? UserId { get; init; }

    /// <summary>
    /// Optional exact action verb filter.
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Action { get; init; }

    /// <summary>
    /// Optional exact entity name filter.
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public string? EntityName { get; init; }

    /// <summary>
    /// Optional exact entity identifier filter.
    /// </summary>
    [FilterColumn(FilterClause.Equal)]
    public string? EntityId { get; init; }

    /// <summary>
    /// Optional inclusive lower bound on <see cref="EntityBase.CreationTimestamp"/>.
    /// </summary>
    [FilterColumn(FilterClause.GreaterThanOrEqual, propertyName: nameof(AuditLogEntity.CreationTimestamp))]
    public DateTimeOffset? From { get; init; }

    /// <summary>
    /// Optional inclusive upper bound on <see cref="EntityBase.CreationTimestamp"/>.
    /// </summary>
    [FilterColumn(FilterClause.LessThanOrEqual, propertyName: nameof(AuditLogEntity.CreationTimestamp))]
    public DateTimeOffset? To { get; init; }
}
