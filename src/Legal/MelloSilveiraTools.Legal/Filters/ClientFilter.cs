using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Entities;

namespace MelloSilveiraTools.Legal.Filters;

/// <summary>
/// Filter model used to query <see cref="ClientEntity"/> records in the <c>clients</c> table.
/// </summary>
[Filter(typeof(ClientEntity))]
public record ClientFilter : FilterBase
{
    /// <summary>Optional company tenant identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? CompanyId { get; init; }

    /// <summary>Optional portal user identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? PortalUserId { get; init; }

    /// <summary>Optional person type filter (<c>PF</c> or <c>PJ</c>).</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? PersonType { get; init; }

    /// <summary>Optional case-insensitive client name substring filter.</summary>
    [FilterColumn(FilterClause.ILike)]
    public string? Name { get; init; }

    /// <summary>Optional exact CPF/CNPJ document number filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? DocumentNumber { get; init; }

    /// <summary>Optional exact email address filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Email { get; init; }

    /// <summary>Optional relationship status filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public string? Status { get; init; }

    /// <summary>Optional responsible user identifier filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public long? ResponsibleUserId { get; init; }

    /// <summary>Optional soft-deletion filter.</summary>
    [FilterColumn(FilterClause.Equal)]
    public bool? IsDeleted { get; init; }
}
