using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MelloSilveiraTools.Legal.Integrations.Banking;

/// <summary>
/// Periodic background worker draining pending <c>webhook_events</c> inbox rows and performing
/// exact auto-reconciliation. Disabled by default; enabled via <see cref="BankingSettings.EnableWebhookInboxProcessor"/>.
/// </summary>
/// <param name="logger">Logger for lifecycle and processing summaries.</param>
/// <param name="bankingService">Banking and reconciliation orchestrator.</param>
/// <param name="timeProvider">Mandatory clock abstraction driving <see cref="PeriodicTimer"/>.</param>
/// <param name="settings">Legal integration settings.</param>
public sealed class WebhookInboxProcessorBackgroundService(
    ILogger<WebhookInboxProcessorBackgroundService> logger,
    IBankingReconciliationService bankingService,
    TimeProvider timeProvider,
    LegalIntegrationsSettings settings) : BackgroundService
{
    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        BankingSettings? banking = settings.Banking;
        if (banking is null || !banking.EnableWebhookInboxProcessor || banking.WebhookInboxIntervalSeconds is not > 0)
        {
            logger.LogInformation("Webhook inbox processor background service is disabled.");
            return;
        }

        TimeSpan interval = TimeSpan.FromSeconds(banking.WebhookInboxIntervalSeconds.Value);
        logger.LogInformation("Webhook inbox processor started with interval {Interval}.", interval);

        using PeriodicTimer timer = new(interval, timeProvider);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                Core.Models.Result<WebhookInboxSummary> result = await bankingService
                    .ProcessPendingWebhooksAsync(cancellationToken: stoppingToken)
                    .ConfigureAwait(false);

                if (result.Success)
                {
                    WebhookInboxSummary summary = result.Data;
                    if (summary.ProcessedCount > 0 || summary.FailedCount > 0)
                    {
                        logger.LogInformation(
                            "Webhook inbox tick completed: Processed={Processed}, AutoReconciled={AutoReconciled}, Failed={Failed}.",
                            summary.ProcessedCount,
                            summary.AutoReconciledCount,
                            summary.FailedCount);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Unhandled failure in webhook inbox processor tick.");
            }
        }
    }
}
