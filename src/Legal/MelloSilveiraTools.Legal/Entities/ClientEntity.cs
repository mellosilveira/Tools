using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Entities;

/// <summary>
/// Represents a law-office client persisted in the <c>clients</c> table.
/// </summary>
[Table("clients")]
public record ClientEntity : SoftDeletableCompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="ClientEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public ClientEntity()
    {
        Name = string.Empty;
    }

    /// <summary>
    /// Optional portal user identifier linked to this client.
    /// </summary>
    [Column]
    public long? PortalUserId { get; init; }

    /// <summary>
    /// Legal person category (<c>PF</c> or <c>PJ</c>).
    /// </summary>
    [Column]
    public string PersonType { get; init; } = "PF";

    /// <summary>
    /// Full legal name of the client.
    /// </summary>
    [Column]
    public required string Name { get; init; }

    /// <summary>
    /// Optional trade name (nome fantasia).
    /// </summary>
    [Column]
    public string? TradeName { get; init; }

    /// <summary>
    /// Optional tax/registry standing status.
    /// </summary>
    [Column]
    public string? RegistrationStatus { get; init; }

    /// <summary>
    /// Optional CPF, CNPJ, or equivalent identification document number.
    /// </summary>
    [Column]
    public string? DocumentNumber { get; init; }

    /// <summary>
    /// Optional primary contact email address.
    /// </summary>
    [Column]
    public string? Email { get; init; }

    /// <summary>
    /// Optional primary contact telephone number.
    /// </summary>
    [Column]
    public string? Phone { get; init; }

    /// <summary>
    /// Optional postal/ZIP code (CEP).
    /// </summary>
    [Column]
    public string? ZipCode { get; init; }

    /// <summary>
    /// Optional street address.
    /// </summary>
    [Column]
    public string? Street { get; init; }

    /// <summary>
    /// Optional street address number.
    /// </summary>
    [Column]
    public string? AddressNumber { get; init; }

    /// <summary>
    /// Optional neighborhood or district.
    /// </summary>
    [Column]
    public string? Neighborhood { get; init; }

    /// <summary>
    /// Optional city name.
    /// </summary>
    [Column]
    public string? City { get; init; }

    /// <summary>
    /// Optional state/UF code.
    /// </summary>
    [Column]
    public string? State { get; init; }

    /// <summary>
    /// Relationship lifecycle status (<c>ativo</c>, <c>prospect</c>, or <c>inativo</c>).
    /// </summary>
    [Column]
    public string Status { get; init; } = "ativo";

    /// <summary>
    /// Optional identifier of the responsible staff user.
    /// </summary>
    [Column]
    public long? ResponsibleUserId { get; init; }

    /// <summary>
    /// Optional free-form notes about the client.
    /// </summary>
    [Column]
    public string? Notes { get; init; }
}
