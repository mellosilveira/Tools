using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Legal.Finance.Entities;

namespace MelloSilveiraTools.Legal.Integrations.Banking;

/// <summary>
/// Coordinates tenant bank accounts, encrypted connections, OFX imports, read-only provider syncs,
/// payment charge/subscription emission, idempotent webhook inbox ingestion/processing, and
/// cent-exact N:M financial reconciliation.
/// </summary>
public interface IBankingReconciliationService
{
    /// <summary>
    /// Lists active (non-deleted) bank accounts for the current tenant company.
    /// </summary>
    Task<Result<IReadOnlyList<BankAccountEntity>>> GetBankAccountsAsync(
        long companyId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a new logical tenant bank account.
    /// </summary>
    Task<Result<BankAccountEntity>> CreateBankAccountAsync(
        long companyId,
        long? actorUserId,
        CreateBankAccountRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Soft-deletes a tenant bank account by identifier.
    /// </summary>
    Task<Result<bool>> SoftDeleteBankAccountAsync(
        long companyId,
        long? actorUserId,
        long bankAccountId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Encrypts and upserts provider connection credentials for a bank account without exposing plaintext secrets.
    /// </summary>
    Task<Result<BankConnectionStatusDto>> UpsertBankConnectionAsync(
        long companyId,
        long? actorUserId,
        long bankAccountId,
        UpsertBankConnectionRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists bank statement lines optionally filtered by bank account and reconciliation status.
    /// </summary>
    Task<Result<IReadOnlyList<BankTransactionEntity>>> GetBankTransactionsAsync(
        long companyId,
        long? bankAccountId,
        string? reconciliationStatus,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Parses an OFX 1.x SGML or 2.x XML statement stream and idempotently inserts entries into <c>bank_transactions</c>.
    /// </summary>
    Task<Result<OfxImportSummary>> ImportOfxAsync(
        long companyId,
        long bankAccountId,
        Stream stream,
        long? actorUserId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Performs an on-demand read-only balance and statement synchronization via the account's <see cref="IBankProvider"/>.
    /// </summary>
    Task<Result<BankSyncSummary>> SyncBankAccountAsync(
        long companyId,
        long bankAccountId,
        long? actorUserId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Synchronizes all active non-OFX/non-manual bank accounts that have an active provider registered.
    /// </summary>
    Task<int> SyncAllActiveBankAccountsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Emits a PIX, Boleto, or Card charge via <see cref="IPaymentProvider"/> and persists charge metadata atomically.
    /// </summary>
    Task<Result<PaymentChargeResult>> CreatePaymentChargeAsync(
        long companyId,
        long financialTransactionId,
        string? paymentMethod,
        string? providerName,
        long? actorUserId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a recurring subscription via <see cref="IPaymentProvider"/> for a <c>partido_mensal</c> fee agreement.
    /// </summary>
    Task<Result<PaymentSubscriptionResult>> CreateAgreementSubscriptionAsync(
        long companyId,
        long feeAgreementId,
        string? paymentMethod,
        string? providerName,
        int? billingCycles,
        long? actorUserId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifies the webhook HMAC-SHA256 signature and idempotently enqueues the event into <c>webhook_events</c>.
    /// </summary>
    Task<Result<EnqueueWebhookResult>> EnqueueWebhookAsync(
        string providerName,
        string rawPayload,
        string? signatureHeader,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Indicates whether the specified payment provider requests HTTP <c>200 OK</c> on webhook receipt.
    /// </summary>
    bool ShouldReturn200OkOnWebhook(string providerName);

    /// <summary>
    /// Drains pending rows from <c>webhook_events</c>, inserts/matches bank transactions, and runs exact auto-reconciliation.
    /// </summary>
    Task<Result<WebhookInboxSummary>> ProcessPendingWebhooksAsync(
        int maxBatchSize = 50,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns pending bank statement entries paired with scored 1-click ledger reconciliation suggestions.
    /// </summary>
    Task<Result<IReadOnlyList<ReconciliationCandidateGroup>>> GetReconciliationCandidatesAsync(
        long companyId,
        long? bankAccountId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically applies manual or 1-click N:M reconciliation enforcing cent-exact allocation math.
    /// </summary>
    Task<Result<ManualReconcileResponse>> ReconcileManualAsync(
        long companyId,
        long? actorUserId,
        ManualReconcileRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks a pending bank statement line as <c>ignored</c> with an audit log entry.
    /// </summary>
    Task<Result<bool>> IgnoreBankTransactionAsync(
        long companyId,
        long? actorUserId,
        long bankTransactionId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists webhook inbox events visible to the current tenant administrator.
    /// </summary>
    Task<Result<IReadOnlyList<WebhookEventEntity>>> GetWebhookEventsAsync(
        long companyId,
        string? status = null,
        CancellationToken cancellationToken = default);
}
