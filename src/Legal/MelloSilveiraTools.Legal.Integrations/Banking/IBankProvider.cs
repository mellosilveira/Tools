using MelloSilveiraTools.Core.Models;

namespace MelloSilveiraTools.Legal.Integrations.Banking;

/// <summary>
/// Read-only abstraction over external banking providers (Stone first, Open Finance ready).
/// Intentionally exposes NO outbound transfer, PIX send, or payout operations in v1.
/// </summary>
public interface IBankProvider
{
    /// <summary>
    /// Canonical provider key (e.g., <c>stone</c>).
    /// </summary>
    string ProviderName { get; }

    /// <summary>
    /// Fetches the current ledger balance for the requested bank account.
    /// </summary>
    /// <param name="context">Account and decrypted credential context.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The latest balance snapshot.</returns>
    Task<Result<BankBalanceSnapshot>> GetBalanceAsync(
        BankProviderRequestContext context,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Fetches a paginated bank statement slice for the requested date window or cursor.
    /// </summary>
    /// <param name="request">Statement query parameters.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A normalized page of statement entries and optional next cursor.</returns>
    Task<Result<BankStatementPage>> GetStatementAsync(
        BankStatementRequest request,
        CancellationToken cancellationToken = default);
}
