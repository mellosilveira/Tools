using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Finance.Entities;

namespace MelloSilveiraTools.Legal.Finance.Filters;

/// <summary>
/// Filter model used to query <see cref="TimeEntryEntity"/> records in the <c>time_entries</c> table.
/// </summary>
[Filter(typeof(TimeEntryEntity))]
public record TimeEntryFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional legal case identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CaseId { get; init; }

    /// <summary>Optional client identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? ClientId { get; init; }

    /// <summary>Optional timekeeper user identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? UserId { get; init; }

    /// <summary>Optional linked financial transaction identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? FinancialTransactionId { get; init; }

    /// <summary>Optional exact entry date filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public DateOnly? EntryDate { get; init; }

    /// <summary>Optional billable flag filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? IsBillable { get; init; }

    /// <summary>Optional billing status filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? BillingStatus { get; init; }

    /// <summary>Optional soft-deletion filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? IsDeleted { get; init; }
}
