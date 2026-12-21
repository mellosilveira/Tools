using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Entities;

/// <summary>
/// Represents a CRM intake lead persisted in the <c>legal_leads</c> table.
/// </summary>
[Table("legal_leads")]
public record LegalLeadEntity : CompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="LegalLeadEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public LegalLeadEntity()
    {
        Name = string.Empty;
    }

    /// <summary>
    /// Prospective client name.
    /// </summary>
    [Column]
    public required string Name { get; init; }

    /// <summary>
    /// Legal person category (<c>PF</c> or <c>PJ</c>).
    /// </summary>
    [Column]
    public string PersonType { get; init; } = "PF";

    /// <summary>
    /// Optional CPF/CNPJ or identification number.
    /// </summary>
    [Column]
    public string? DocumentNumber { get; init; }

    /// <summary>
    /// Optional contact telephone number.
    /// </summary>
    [Column]
    public string? Phone { get; init; }

    /// <summary>
    /// Optional contact email address.
    /// </summary>
    [Column]
    public string? Email { get; init; }

    /// <summary>
    /// Legal practice area of interest.
    /// </summary>
    [Column]
    public string PracticeArea { get; init; } = "Cível";

    /// <summary>
    /// Acquisition channel (<c>indicacao</c>, <c>whatsapp</c>, <c>site</c>, <c>redes_sociais</c>, or <c>outro</c>).
    /// </summary>
    [Column]
    public string Origin { get; init; } = "outro";

    /// <summary>
    /// CRM pipeline stage (<c>novo_contato</c>, <c>em_triagem</c>, <c>proposta_enviada</c>, <c>fechado</c>, or <c>arquivado</c>).
    /// </summary>
    [Column]
    public string Stage { get; init; } = "novo_contato";

    /// <summary>
    /// Optional estimated fee or case value.
    /// </summary>
    [Column]
    public decimal? EstimatedValue { get; init; }

    /// <summary>
    /// Optional intake summary.
    /// </summary>
    [Column]
    public string? Summary { get; init; }

    /// <summary>
    /// Optional responsible user identifier.
    /// </summary>
    [Column]
    public long? ResponsibleUserId { get; init; }

    /// <summary>
    /// Optional client identifier created upon lead conversion.
    /// </summary>
    [Column]
    public long? ConvertedClientId { get; init; }

    /// <summary>
    /// Optional legal case identifier created upon lead conversion.
    /// </summary>
    [Column]
    public long? ConvertedCaseId { get; init; }
}
