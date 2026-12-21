using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MelloSilveiraTools.Legal.Integrations.Banking;

/// <summary>
/// Periodic background worker polling active connected bank accounts (read-only balance &amp; statement)
/// as a safety net for delayed webhooks. Disabled by default; enabled via <see cref="BankingSettings.EnableBankSyncFallback"/>.
/// </summary>
/// <param name="logger">Logger for lifecycle and sync summaries.</param>
/// <param name="bankingService">Banking and reconciliation orchestrator.</param>
/// <param name="timeProvider">Mandatory clock abstraction driving <see cref="PeriodicTimer"/>.</param>
/// <param name="settings">Legal integration settings.</param>
public sealed class BankSyncFallbackBackgroundService(
    ILogger<BankSyncFallbackBackgroundService> logger,
    IBankingReconciliationService bankingService,
    TimeProvider timeProvider,
    LegalIntegrationsSettings settings) : BackgroundService
{
    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        BankingSettings? banking = settings.Banking;
        if (banking is null || !banking.EnableBankSyncFallback || banking.BankSyncFallbackIntervalMinutes is not > 0)
        {
            logger.LogInformation("Bank sync fallback background service is disabled.");
            return;
        }

        TimeSpan interval = TimeSpan.FromMinutes(banking.BankSyncFallbackIntervalMinutes.Value);
        logger.LogInformation("Bank sync fallback started with interval {Interval}.", interval);

        using PeriodicTimer timer = new(interval, timeProvider);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                int syncedCount = await bankingService.SyncAllActiveBankAccountsAsync(stoppingToken).ConfigureAwait(false);
                if (syncedCount > 0)
                    logger.LogInformation("Bank sync fallback tick completed: SyncedAccounts={Count}.", syncedCount);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Unhandled failure in bank sync fallback tick.");
            }
        }
    }
}
