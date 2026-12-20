using MelloSilveiraTools.Database.RelationalDatabase.Attributes;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.Legal.Entities;

/// <summary>
/// Represents a contract lifecycle management (CLM) document persisted in the <c>contract_documents</c> table.
/// </summary>
[Table("contract_documents")]
public record ContractDocumentEntity : SoftDeletableCompanyScopedEntityBase
{
    /// <summary>
    /// Initializes a new instance of <see cref="ContractDocumentEntity"/> for persistence mapping and deserialization.
    /// </summary>
    [SetsRequiredMembers]
    public ContractDocumentEntity()
    {
        Title = string.Empty;
    }

    /// <summary>
    /// Optional source document template identifier (<c>document_templates.id</c>).
    /// </summary>
    [Column]
    public long? TemplateId { get; init; }

    /// <summary>
    /// Owning client identifier (<c>clients.id</c>).
    /// </summary>
    [Column]
    public long ClientId { get; init; }

    /// <summary>
    /// Optional associated legal case identifier (<c>legal_cases.id</c>).
    /// </summary>
    [Column]
    public long? CaseId { get; init; }

    /// <summary>
    /// Contract document title.
    /// </summary>
    [Column]
    public required string Title { get; init; }

    /// <summary>
    /// Document kind constrained by <c>ck_contract_documents_doc_type</c>.
    /// </summary>
    [Column]
    public string DocType { get; init; } = "outro";

    /// <summary>
    /// Optional rendered HTML/text content.
    /// </summary>
    [Column]
    public string? RenderedContent { get; init; }

    /// <summary>
    /// Optional JSON structure storing contract clauses.
    /// </summary>
    [Column]
    public string? ClausesJson { get; init; }

    /// <summary>
    /// Sequential document version number.
    /// </summary>
    [Column]
    public int VersionNumber { get; init; } = 1;

    /// <summary>
    /// CLM lifecycle status (<c>rascunho</c>, <c>em_revisao</c>, <c>aguardando_assinatura</c>, <c>assinado_vigente</c>, or <c>encerrado</c>).
    /// </summary>
    [Column]
    public string LifecycleStatus { get; init; } = "rascunho";

    /// <summary>
    /// Confidentiality tier (<c>público</c>, <c>interno</c>, <c>confidencial</c>, or <c>restrito</c>).
    /// </summary>
    [Column]
    public string ConfidentialityLevel { get; init; } = "interno";

    /// <summary>
    /// Signature workflow method (<c>govbr_gratuito</c>, <c>icp_brasil</c>, <c>link_externo</c>, or <c>fisica</c>).
    /// </summary>
    [Column]
    public string SignatureMethod { get; init; } = "govbr_gratuito";

    /// <summary>
    /// Optional external e-signature URL.
    /// </summary>
    [Column]
    public string? ExternalSignatureUrl { get; init; }

    /// <summary>
    /// Optional effective start date.
    /// </summary>
    [Column]
    public DateOnly? StartDate { get; init; }

    /// <summary>
    /// Optional contract expiration date.
    /// </summary>
    [Column]
    public DateOnly? ExpirationDate { get; init; }

    /// <summary>
    /// Indicates whether the contract renews automatically.
    /// </summary>
    [Column]
    public bool AutoRenew { get; init; }

    /// <summary>
    /// Inflation readjustment index (<c>IPCA</c>, <c>IGPM</c>, <c>SELIC</c>, or <c>nenhum</c>).
    /// </summary>
    [Column]
    public string ReadjustmentIndex { get; init; } = "nenhum";

    /// <summary>
    /// Optional finalized vault document identifier (<c>documents.id</c>).
    /// </summary>
    [Column]
    public long? FinalVaultDocumentId { get; init; }

    /// <summary>
    /// Optional responsible user identifier.
    /// </summary>
    [Column]
    public long? ResponsibleUserId { get; init; }

    /// <summary>
    /// Indicates whether the contract is visible in the client portal.
    /// </summary>
    [Column]
    public bool VisibleInPortal { get; init; }

    /// <summary>
    /// UTC timestamp of the last update.
    /// </summary>
    [Column]
    public DateTimeOffset UpdatedAt { get; init; }
}
