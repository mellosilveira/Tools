using System.Text.Json.Serialization;

namespace MelloSilveiraTools.Legal.Integrations.Banking;

/// <summary>
/// Context passed to read-only <see cref="IBankProvider"/> operations for a tenant bank account.
/// </summary>
/// <param name="CompanyId">Owning tenant company identifier.</param>
/// <param name="BankAccountId">Internal bank account identifier (<c>bank_accounts.id</c>).</param>
/// <param name="ExternalAccountId">Provider-assigned external account identifier.</param>
/// <param name="DecryptedCredentials">Optional decrypted credential JSON/token envelope resolved from <c>bank_connections</c>.</param>
/// <param name="DecryptedCertificateReference">Optional decrypted certificate reference resolved from <c>bank_connections</c>.</param>
public sealed record BankProviderRequestContext(
    long CompanyId,
    long BankAccountId,
    string? ExternalAccountId,
    string? DecryptedCredentials,
    string? DecryptedCertificateReference);

/// <summary>
/// Request parameters for fetching a page of bank statement entries from an <see cref="IBankProvider"/>.
/// </summary>
/// <param name="Context">Account and credential context.</param>
/// <param name="StartDate">Inclusive UTC start date filter.</param>
/// <param name="EndDate">Inclusive UTC end date filter.</param>
/// <param name="Cursor">Optional provider pagination cursor.</param>
public sealed record BankStatementRequest(
    BankProviderRequestContext Context,
    DateTimeOffset? StartDate,
    DateTimeOffset? EndDate,
    string? Cursor);

/// <summary>
/// Read-only balance snapshot returned by an <see cref="IBankProvider"/>.
/// </summary>
/// <param name="Balance">Current ledger balance (<c>NUMERIC(18,2)</c>).</param>
/// <param name="Currency">ISO 4217 currency code (defaults to <c>BRL</c>).</param>
/// <param name="AsOf">UTC timestamp of the snapshot.</param>
public readonly record struct BankBalanceSnapshot(
    decimal Balance,
    string Currency,
    DateTimeOffset AsOf);

/// <summary>
/// Normalized statement entry emitted by <see cref="IBankProvider"/> or <see cref="OfxStatementParser"/>.
/// </summary>
/// <param name="ExternalTransactionId">Unique provider or OFX <c>FITID</c> identifier.</param>
/// <param name="OccurredAt">UTC timestamp when the movement occurred or posted.</param>
/// <param name="Amount">Absolute positive monetary amount rounded to 2 decimal places.</param>
/// <param name="Direction">Movement direction (<c>credit</c> or <c>debit</c>).</param>
/// <param name="PaymentRail">Optional normalized payment rail (<c>pix</c>, <c>ted</c>, <c>doc</c>, <c>boleto</c>, <c>card</c>, <c>ofx</c>, <c>other</c>).</param>
/// <param name="CounterpartyName">Optional counterparty name.</param>
/// <param name="CounterpartyDocument">Optional counterparty CPF/CNPJ digits.</param>
/// <param name="Description">Optional statement memo/description.</param>
/// <param name="ExternalChargeId">Optional external charge identifier for exact auto-reconciliation.</param>
/// <param name="RawPayloadJson">Optional serialized raw line payload.</param>
public sealed record BankStatementEntry(
    string ExternalTransactionId,
    DateTimeOffset OccurredAt,
    decimal Amount,
    string Direction,
    string? PaymentRail,
    string? CounterpartyName,
    string? CounterpartyDocument,
    string? Description,
    string? ExternalChargeId,
    string? RawPayloadJson);

/// <summary>
/// Paginated statement response returned by <see cref="IBankProvider.GetStatementAsync"/>.
/// </summary>
/// <param name="Entries">Normalized statement entries in this page.</param>
/// <param name="NextCursor">Optional cursor for subsequent pages.</param>
/// <param name="Balance">Optional updated balance snapshot returned alongside the statement.</param>
public sealed record BankStatementPage(
    IReadOnlyList<BankStatementEntry> Entries,
    string? NextCursor,
    BankBalanceSnapshot? Balance);

/// <summary>
/// Parsed OFX bank statement containing normalized lines and optional ledger balance metadata.
/// </summary>
/// <param name="Format">Detected OFX format (<c>sgml-1.x</c> or <c>xml-2.x</c>).</param>
/// <param name="BankId">Optional OFX <c>BANKID</c>.</param>
/// <param name="AccountId">Optional OFX <c>ACCTID</c>.</param>
/// <param name="Currency">Optional OFX <c>CURDEF</c>.</param>
/// <param name="LedgerBalance">Optional OFX <c>LEDGERBAL/BALAMT</c>.</param>
/// <param name="LedgerBalanceDate">Optional OFX <c>LEDGERBAL/DTASOF</c>.</param>
/// <param name="Transactions">Parsed statement entries.</param>
public sealed record OfxParsedStatement(
    string Format,
    string? BankId,
    string? AccountId,
    string? Currency,
    decimal? LedgerBalance,
    DateTimeOffset? LedgerBalanceDate,
    IReadOnlyList<BankStatementEntry> Transactions);

/// <summary>
/// Provider request payload to create a PIX, Boleto, or Card charge for a financial transaction.
/// </summary>
/// <param name="CompanyId">Owning tenant company identifier.</param>
/// <param name="FinancialTransactionId">Target ledger transaction identifier.</param>
/// <param name="Amount">Charge amount in BRL (<c>NUMERIC(18,2)</c>).</param>
/// <param name="PaymentMethod">Requested payment method (<c>pix</c>, <c>boleto</c>, or <c>cartao</c>).</param>
/// <param name="Description">Human-readable charge description.</param>
/// <param name="DueDate">Optional due date for boleto/invoice expiration.</param>
/// <param name="CustomerName">Optional customer full name or legal name.</param>
/// <param name="CustomerDocument">Optional customer CPF/CNPJ digits.</param>
/// <param name="CustomerEmail">Optional customer email address.</param>
public sealed record CreatePaymentChargeProviderRequest(
    long CompanyId,
    long FinancialTransactionId,
    decimal Amount,
    string PaymentMethod,
    string Description,
    DateOnly? DueDate,
    string? CustomerName,
    string? CustomerDocument,
    string? CustomerEmail);

/// <summary>
/// Normalized result returned by <see cref="IPaymentProvider"/> when creating or querying a charge.
/// </summary>
/// <param name="ExternalChargeId">Provider charge identifier.</param>
/// <param name="Provider">Provider key (e.g., <c>pagarme</c>).</param>
/// <param name="Status">Normalized provider status string.</param>
/// <param name="Amount">Charge amount in BRL.</param>
/// <param name="PaymentLinkUrl">Optional hosted checkout/payment URL.</param>
/// <param name="PixQrCode">Optional PIX QR code URL or payload.</param>
/// <param name="PixCopyPaste">Optional PIX copy-and-paste EMV code.</param>
/// <param name="BoletoBarcode">Optional boleto digitable line/barcode.</param>
/// <param name="BoletoUrl">Optional boleto PDF/HTML URL.</param>
/// <param name="PaidAt">Optional UTC timestamp when settled.</param>
public sealed record PaymentChargeResult(
    string ExternalChargeId,
    string Provider,
    string Status,
    decimal Amount,
    string? PaymentLinkUrl,
    string? PixQrCode,
    string? PixCopyPaste,
    string? BoletoBarcode,
    string? BoletoUrl,
    DateTimeOffset? PaidAt);

/// <summary>
/// Provider request payload to create a recurring subscription for a <c>partido_mensal</c> fee agreement.
/// </summary>
/// <param name="CompanyId">Owning tenant company identifier.</param>
/// <param name="FeeAgreementId">Target fee agreement identifier.</param>
/// <param name="Amount">Monthly recurring amount in BRL.</param>
/// <param name="PaymentMethod">Requested payment method (<c>pix</c>, <c>boleto</c>, or <c>cartao</c>).</param>
/// <param name="Description">Human-readable subscription description.</param>
/// <param name="FirstDueDate">First billing date.</param>
/// <param name="BillingCycles">Optional total number of billing cycles.</param>
/// <param name="CustomerName">Optional customer name.</param>
/// <param name="CustomerDocument">Optional customer CPF/CNPJ digits.</param>
/// <param name="CustomerEmail">Optional customer email address.</param>
public sealed record CreatePaymentSubscriptionProviderRequest(
    long CompanyId,
    long FeeAgreementId,
    decimal Amount,
    string PaymentMethod,
    string Description,
    DateOnly FirstDueDate,
    int? BillingCycles,
    string? CustomerName,
    string? CustomerDocument,
    string? CustomerEmail);

/// <summary>
/// Normalized result returned by <see cref="IPaymentProvider.CreateSubscriptionAsync"/>.
/// </summary>
/// <param name="ExternalSubscriptionId">Provider subscription identifier.</param>
/// <param name="Provider">Provider key (e.g., <c>pagarme</c>).</param>
/// <param name="Status">Normalized subscription status.</param>
/// <param name="Amount">Recurring charge amount in BRL.</param>
/// <param name="NextBillingDate">Optional next scheduled billing date.</param>
/// <param name="PaymentLinkUrl">Optional hosted payment URL.</param>
public sealed record PaymentSubscriptionResult(
    string ExternalSubscriptionId,
    string Provider,
    string Status,
    decimal Amount,
    DateOnly? NextBillingDate,
    string? PaymentLinkUrl);

/// <summary>
/// Normalized event parsed from a raw payment or banking webhook payload.
/// </summary>
/// <param name="ExternalEventId">Provider unique event identifier.</param>
/// <param name="EventType">Provider event type (e.g., <c>charge.paid</c>).</param>
/// <param name="ExternalChargeId">Optional external charge identifier associated with the event.</param>
/// <param name="Amount">Optional settled/charged amount in BRL.</param>
/// <param name="Direction">Normalized direction (<c>credit</c> or <c>debit</c>).</param>
/// <param name="PaymentRail">Optional normalized payment rail.</param>
/// <param name="OccurredAt">UTC timestamp when the event occurred.</param>
/// <param name="CounterpartyName">Optional counterparty name.</param>
/// <param name="CounterpartyDocument">Optional counterparty CPF/CNPJ digits.</param>
/// <param name="Description">Optional event description.</param>
/// <param name="IsSettlementEvent">Indicates whether this event represents a paid/settled charge.</param>
public sealed record ParsedWebhookEvent(
    string ExternalEventId,
    string EventType,
    string? ExternalChargeId,
    decimal? Amount,
    string Direction,
    string? PaymentRail,
    DateTimeOffset OccurredAt,
    string? CounterpartyName,
    string? CounterpartyDocument,
    string? Description,
    bool IsSettlementEvent);

/// <summary>
/// Request payload to create a new logical bank account.
/// </summary>
public sealed record CreateBankAccountRequest
{
    /// <summary>Financial institution display name.</summary>
    public required string InstitutionName { get; init; }

    /// <summary>Banking provider identifier (<c>ofx</c>, <c>stone</c>, <c>open_finance</c>, or <c>manual</c>).</summary>
    public required string Provider { get; init; }

    /// <summary>Optional external account identifier assigned by the provider.</summary>
    public string? ExternalAccountId { get; init; }

    /// <summary>Human-readable account label.</summary>
    public required string AccountLabel { get; init; }

    /// <summary>Optional initial known ledger balance.</summary>
    public decimal? CurrentBalance { get; init; }
}

/// <summary>
/// Request payload to store or rotate encrypted banking connection credentials for an account.
/// Plaintext credentials are encrypted via <c>ILegalSecretProtector</c> and never returned.
/// </summary>
public sealed record UpsertBankConnectionRequest
{
    /// <summary>Provider identifier matching the account connection (e.g., <c>stone</c>).</summary>
    public required string Provider { get; init; }

    /// <summary>Plaintext credentials JSON/token payload to encrypt at rest.</summary>
    public required string Credentials { get; init; }

    /// <summary>Optional plaintext mTLS certificate reference to encrypt at rest.</summary>
    public string? CertificateReference { get; init; }
}

/// <summary>
/// Non-sensitive projection of a stored bank connection without exposing plaintext or ciphertext secrets.
/// </summary>
/// <param name="Id">Connection identifier.</param>
/// <param name="BankAccountId">Linked bank account identifier.</param>
/// <param name="Provider">Provider identifier.</param>
/// <param name="HasCredentials">Always <see langword="true"/> when credentials are stored.</param>
/// <param name="HasCertificateReference">Indicates whether a certificate reference is stored.</param>
/// <param name="Status">Connection status (<c>active</c>, <c>error</c>, or <c>disconnected</c>).</param>
/// <param name="LastError">Optional last error message.</param>
/// <param name="UpdatedAt">UTC timestamp of last update.</param>
public sealed record BankConnectionStatusDto(
    long Id,
    long BankAccountId,
    string Provider,
    bool HasCredentials,
    bool HasCertificateReference,
    string Status,
    string? LastError,
    DateTimeOffset UpdatedAt);

/// <summary>
/// Result summary returned after importing an OFX bank statement.
/// </summary>
/// <param name="BankAccountId">Target bank account identifier.</param>
/// <param name="Format">Detected OFX format (<c>sgml-1.x</c> or <c>xml-2.x</c>).</param>
/// <param name="TotalParsed">Total statement lines parsed from the OFX file.</param>
/// <param name="ImportedCount">New statement rows inserted into <c>bank_transactions</c>.</param>
/// <param name="SkippedCount">Duplicate statement rows skipped idempotently.</param>
/// <param name="UpdatedBalance">Optional ledger balance extracted from <c>LEDGERBAL</c>.</param>
public readonly record struct OfxImportSummary(
    long BankAccountId,
    string Format,
    int TotalParsed,
    int ImportedCount,
    int SkippedCount,
    decimal? UpdatedBalance);

/// <summary>
/// Result summary returned after synchronizing a bank account with its <see cref="IBankProvider"/>.
/// </summary>
/// <param name="BankAccountId">Target bank account identifier.</param>
/// <param name="Provider">Banking provider key.</param>
/// <param name="Balance">Latest balance fetched from the provider.</param>
/// <param name="FetchedCount">Total statement lines returned by the provider.</param>
/// <param name="ImportedCount">New statement rows inserted into <c>bank_transactions</c>.</param>
/// <param name="SkippedCount">Duplicate statement rows skipped idempotently.</param>
/// <param name="SyncedAt">UTC timestamp of the sync run.</param>
public readonly record struct BankSyncSummary(
    long BankAccountId,
    string Provider,
    decimal Balance,
    int FetchedCount,
    int ImportedCount,
    int SkippedCount,
    DateTimeOffset SyncedAt);

/// <summary>
/// Result summary returned after processing pending rows from the <c>webhook_events</c> inbox.
/// </summary>
/// <param name="ProcessedCount">Number of webhook events marked <c>processed</c>.</param>
/// <param name="AutoReconciledCount">Number of charges automatically reconciled with open ledger rows.</param>
/// <param name="FailedCount">Number of webhook events that threw errors and were recorded as <c>failed</c> or retried.</param>
public readonly record struct WebhookInboxSummary(
    int ProcessedCount,
    int AutoReconciledCount,
    int FailedCount);

/// <summary>
/// Result returned when enqueueing an incoming signed webhook into <c>webhook_events</c>.
/// </summary>
/// <param name="EventId">Database identifier of the new or existing webhook event row.</param>
/// <param name="Inserted"><see langword="true"/> if newly inserted; <see langword="false"/> if duplicate.</param>
/// <param name="Provider">Normalized webhook provider key.</param>
/// <param name="ExternalEventId">Provider external event identifier.</param>
public sealed record EnqueueWebhookResult(
    long EventId,
    bool Inserted,
    string Provider,
    string ExternalEventId);

/// <summary>
/// Scored candidate match linking a pending bank statement line to an open financial ledger entry.
/// </summary>
/// <param name="FinancialTransactionId">Open <c>financial_transactions.id</c>.</param>
/// <param name="Description">Ledger entry description.</param>
/// <param name="Amount">Ledger entry monetary amount.</param>
/// <param name="DueDate">Optional ledger entry due date.</param>
/// <param name="ClientName">Optional client name.</param>
/// <param name="ClientDocument">Optional client CPF/CNPJ digits.</param>
/// <param name="ExternalChargeId">Optional external charge identifier.</param>
/// <param name="Score">Match score (<c>100</c> exact charge ID, <c>90</c> amount+window+CPF/CNPJ, <c>75</c> amount+window, <c>50</c> close/partial).</param>
/// <param name="Reason">Short human-readable rationale for the score.</param>
public sealed record ReconciliationCandidateItem(
    long FinancialTransactionId,
    string Description,
    decimal Amount,
    DateOnly? DueDate,
    string? ClientName,
    string? ClientDocument,
    string? ExternalChargeId,
    int Score,
    string Reason);

/// <summary>
/// Pending bank statement line paired with its ranked 1-click reconciliation suggestions.
/// </summary>
/// <param name="BankTransactionId">Pending <c>bank_transactions.id</c>.</param>
/// <param name="BankAccountId">Owning bank account identifier.</param>
/// <param name="OccurredAt">UTC timestamp when the bank entry occurred.</param>
/// <param name="Amount">Bank entry monetary amount.</param>
/// <param name="Direction">Movement direction (<c>credit</c> or <c>debit</c>).</param>
/// <param name="PaymentRail">Optional payment rail.</param>
/// <param name="CounterpartyName">Optional counterparty name.</param>
/// <param name="CounterpartyDocument">Optional counterparty CPF/CNPJ digits.</param>
/// <param name="Description">Optional statement memo.</param>
/// <param name="ExternalChargeId">Optional external charge identifier.</param>
/// <param name="Candidates">Scored candidate ledger entries ordered by descending score.</param>
public sealed record ReconciliationCandidateGroup(
    long BankTransactionId,
    long BankAccountId,
    DateTimeOffset OccurredAt,
    decimal Amount,
    string Direction,
    string? PaymentRail,
    string? CounterpartyName,
    string? CounterpartyDocument,
    string? Description,
    string? ExternalChargeId,
    IReadOnlyList<ReconciliationCandidateItem> Candidates);

/// <summary>
/// Single N:M allocation link submitted to <c>POST /api/v1/legal/banking/reconciliation/match</c>.
/// </summary>
public sealed record ReconciliationAllocationInput
{
    /// <summary>Target <c>bank_transactions.id</c>.</summary>
    public required long BankTransactionId { get; init; }

    /// <summary>Target <c>financial_transactions.id</c>.</summary>
    public required long FinancialTransactionId { get; init; }

    /// <summary>Positive allocated monetary amount (<c>NUMERIC(18,2)</c>).</summary>
    public required decimal AllocatedAmount { get; init; }

    /// <summary>Optional signed adjustment amount (<c>NUMERIC(18,2)</c>).</summary>
    public decimal AdjustmentAmount { get; init; }

    /// <summary>Optional adjustment reason (<c>juros_multa</c>, <c>tarifa_bancaria</c>, <c>desconto</c>, or <c>pagamento_parcial</c>).</summary>
    public string? AdjustmentReason { get; init; }
}

/// <summary>
/// Request payload for manual or 1-click N:M bank reconciliation.
/// </summary>
public sealed record ManualReconcileRequest
{
    /// <summary>One or more N:M allocation lines to apply atomically.</summary>
    public required IReadOnlyList<ReconciliationAllocationInput> Allocations { get; init; }
}

/// <summary>
/// Result returned after atomically applying a manual reconciliation batch.
/// </summary>
/// <param name="CreatedReconciliationIds">Identifiers of created <c>financial_reconciliations</c> rows.</param>
/// <param name="BankTransactionIdsUpdated">Bank transaction IDs updated.</param>
/// <param name="FinancialTransactionIdsUpdated">Financial transaction IDs updated.</param>
/// <param name="IsPartial">Indicates whether the allocation was recorded as a partial payment.</param>
public sealed record ManualReconcileResponse(
    IReadOnlyList<long> CreatedReconciliationIds,
    IReadOnlyList<long> BankTransactionIdsUpdated,
    IReadOnlyList<long> FinancialTransactionIdsUpdated,
    bool IsPartial);

/// <summary>
/// Request payload to emit a PIX, Boleto, or Card charge for an open <c>financial_transactions</c> row.
/// </summary>
public sealed record CreateChargeEndpointRequest
{
    /// <summary>Optional override payment method (<c>pix</c>, <c>boleto</c>, or <c>cartao</c>). Defaults to transaction method or <c>pix</c>.</summary>
    public string? PaymentMethod { get; init; }

    /// <summary>Optional provider override (defaults to <c>pagarme</c>).</summary>
    public string? Provider { get; init; }
}

/// <summary>
/// Request payload to create a recurring subscription for a <c>partido_mensal</c> fee agreement.
/// </summary>
public sealed record CreateSubscriptionEndpointRequest
{
    /// <summary>Optional payment method (<c>pix</c>, <c>boleto</c>, or <c>cartao</c>). Defaults to <c>pix</c>.</summary>
    public string? PaymentMethod { get; init; }

    /// <summary>Optional provider override (defaults to <c>pagarme</c>).</summary>
    public string? Provider { get; init; }

    /// <summary>Optional billing cycles override.</summary>
    public int? BillingCycles { get; init; }
}

/// <summary>
/// Result of validating cent-exact N:M reconciliation allocation math.
/// </summary>
/// <param name="IsValid"><see langword="true"/> when the allocation satisfies cent-exact rules.</param>
/// <param name="IsPartial"><see langword="true"/> when a <c>pagamento_parcial</c> adjustment is present.</param>
/// <param name="TotalAllocated">Rounded sum of <c>allocated_amount</c>.</param>
/// <param name="TotalAdjustment">Rounded sum of <c>adjustment_amount</c>.</param>
/// <param name="EffectiveTotal">Rounded <c>TotalAllocated + TotalAdjustment</c>.</param>
/// <param name="ErrorMessage">Validation failure message when <paramref name="IsValid"/> is <see langword="false"/>.</param>
public readonly record struct ReconciliationAllocationValidationResult(
    bool IsValid,
    bool IsPartial,
    decimal TotalAllocated,
    decimal TotalAdjustment,
    decimal EffectiveTotal,
    string? ErrorMessage);

/// <summary>
/// Input snapshot for pure DB-free reconciliation candidate scoring.
/// </summary>
/// <param name="BankAmount">Bank statement monetary amount.</param>
/// <param name="BankOccurredAt">UTC timestamp of bank movement.</param>
/// <param name="BankExternalChargeId">Optional external charge identifier on bank entry.</param>
/// <param name="BankCounterpartyDocument">Optional counterparty CPF/CNPJ digits on bank entry.</param>
/// <param name="FinancialAmount">Financial ledger entry monetary amount.</param>
/// <param name="FinancialDueDate">Optional financial ledger entry due date.</param>
/// <param name="FinancialExternalChargeId">Optional external charge identifier on financial entry.</param>
/// <param name="ClientDocument">Optional client CPF/CNPJ digits linked to the financial entry.</param>
public readonly record struct ReconciliationScoreInput(
    decimal BankAmount,
    DateTimeOffset BankOccurredAt,
    string? BankExternalChargeId,
    string? BankCounterpartyDocument,
    decimal FinancialAmount,
    DateOnly? FinancialDueDate,
    string? FinancialExternalChargeId,
    string? ClientDocument);

/// <summary>
/// Pure score outcome produced by <see cref="BankingReconciliationService.ScoreCandidate"/>.
/// </summary>
/// <param name="Score">Score value (<c>100</c>, <c>90</c>, <c>75</c>, <c>50</c>, or <c>0</c>).</param>
/// <param name="Reason">Short human-readable rationale for the score.</param>
public readonly record struct ReconciliationScoreResult(
    int Score,
    string Reason);

/// <summary>
/// Minimal JSON DTO for serializing Pagar.me V5 charge requests under Native AOT.
/// </summary>
internal sealed record PagarMeCreateOrderRequest(
    [property: JsonPropertyName("customer")] PagarMeCustomerDto Customer,
    [property: JsonPropertyName("items")] PagarMeItemDto[] Items,
    [property: JsonPropertyName("payments")] PagarMePaymentDto[] Payments);

/// <summary>
/// Minimal JSON DTO for Pagar.me V5 customer payloads.
/// </summary>
internal sealed record PagarMeCustomerDto(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("email")] string? Email,
    [property: JsonPropertyName("document")] string? Document,
    [property: JsonPropertyName("type")] string Type);

/// <summary>
/// Minimal JSON DTO for Pagar.me V5 order item payloads.
/// </summary>
internal sealed record PagarMeItemDto(
    [property: JsonPropertyName("amount")] int Amount,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("quantity")] int Quantity,
    [property: JsonPropertyName("code")] string Code);

/// <summary>
/// Minimal JSON DTO for Pagar.me V5 payment method payloads.
/// </summary>
internal sealed record PagarMePaymentDto(
    [property: JsonPropertyName("payment_method")] string PaymentMethod,
    [property: JsonPropertyName("pix")] PagarMePixDto? Pix,
    [property: JsonPropertyName("boleto")] PagarMeBoletoDto? Boleto);

/// <summary>
/// Minimal JSON DTO for Pagar.me V5 PIX payment details.
/// </summary>
internal sealed record PagarMePixDto(
    [property: JsonPropertyName("expires_in")] int ExpiresIn);

/// <summary>
/// Minimal JSON DTO for Pagar.me V5 boleto payment details.
/// </summary>
internal sealed record PagarMeBoletoDto(
    [property: JsonPropertyName("instructions")] string Instructions,
    [property: JsonPropertyName("due_at")] string? DueAt);

/// <summary>
/// Minimal JSON DTO for Pagar.me V5 subscription requests.
/// </summary>
internal sealed record PagarMeCreateSubscriptionRequest(
    [property: JsonPropertyName("payment_method")] string PaymentMethod,
    [property: JsonPropertyName("interval")] string Interval,
    [property: JsonPropertyName("interval_count")] int IntervalCount,
    [property: JsonPropertyName("billing_type")] string BillingType,
    [property: JsonPropertyName("start_at")] string StartAt,
    [property: JsonPropertyName("cycles")] int? Cycles,
    [property: JsonPropertyName("customer")] PagarMeCustomerDto Customer,
    [property: JsonPropertyName("items")] PagarMeSubscriptionItemDto[] Items);

/// <summary>
/// Minimal JSON DTO for Pagar.me V5 subscription item payloads.
/// </summary>
internal sealed record PagarMeSubscriptionItemDto(
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("quantity")] int Quantity,
    [property: JsonPropertyName("pricing_scheme")] PagarMePricingSchemeDto PricingScheme);

/// <summary>
/// Minimal JSON DTO for Pagar.me V5 pricing scheme payloads.
/// </summary>
internal sealed record PagarMePricingSchemeDto(
    [property: JsonPropertyName("price")] int Price);

/// <summary>
/// Internal JSON payload stored inside <c>audit_logs.details_json</c> for banking and reconciliation actions.
/// </summary>
internal sealed record BankingAuditDetails(
    string Operation,
    long? BankAccountId,
    long? BankTransactionId,
    long? FinancialTransactionId,
    string? ExternalReference,
    decimal? Amount,
    string? Reason);

/// <summary>
/// Internal raw JSON snapshot persisted inside <c>bank_transactions.raw_payload_json</c> for OFX imports.
/// </summary>
internal sealed record OfxRawLinePayload(
    string FitId,
    string? TrnType,
    string RawDate,
    decimal SignedAmount,
    string? Name,
    string? Memo);
