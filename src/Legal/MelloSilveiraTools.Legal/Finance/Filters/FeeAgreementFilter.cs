using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Finance.Entities;

namespace MelloSilveiraTools.Legal.Finance.Filters;

/// <summary>
/// Filter model used to query <see cref="FeeAgreementEntity"/> records in the <c>fee_agreements</c> table.
/// </summary>
[Filter(typeof(FeeAgreementEntity))]
public record FeeAgreementFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional client identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? ClientId { get; init; }

    /// <summary>Optional legal case identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CaseId { get; init; }

    /// <summary>Optional billing model filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? BillingModel { get; init; }

    /// <summary>Optional status filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Status { get; init; }

    /// <summary>Optional soft-deletion filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? IsDeleted { get; init; }
}
