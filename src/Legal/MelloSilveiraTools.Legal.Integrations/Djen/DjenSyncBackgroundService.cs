using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MelloSilveiraTools.Legal.Integrations.Djen;

/// <summary>
/// Periodic background worker synchronizing active monitored OAB registrations with the CNJ DJEN API.
/// Disabled by default; runs only when <see cref="LegalIntegrationsSettings.EnableDjenBackgroundSync"/> is
/// <see langword="true"/> and <see cref="LegalIntegrationsSettings.DjenSyncIntervalMinutes"/> is greater than zero.
/// </summary>
/// <param name="logger">Logger for lifecycle and sync summaries.</param>
/// <param name="djenSyncService">DJEN synchronization service.</param>
/// <param name="timeProvider">Mandatory clock abstraction driving <see cref="PeriodicTimer"/>.</param>
/// <param name="settings">Legal integration settings.</param>
public sealed class DjenSyncBackgroundService(
    ILogger<DjenSyncBackgroundService> logger,
    IDjenSyncService djenSyncService,
    TimeProvider timeProvider,
    LegalIntegrationsSettings settings) : BackgroundService
{
    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!settings.EnableDjenBackgroundSync || settings.DjenSyncIntervalMinutes is not > 0)
        {
            logger.LogInformation("DJEN background sync is disabled.");
            return;
        }

        TimeSpan interval = TimeSpan.FromMinutes(settings.DjenSyncIntervalMinutes.Value);
        logger.LogInformation("DJEN background sync started with interval {Interval}.", interval);

        using PeriodicTimer timer = new(interval, timeProvider);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                DjenSyncSummary summary = await djenSyncService.SyncAllActiveOabsAsync(stoppingToken).ConfigureAwait(false);
                logger.LogInformation(
                    "DJEN background sync completed: OABs={OabsProcessed}, Fetched={Fetched}, Inserted={Inserted}, Skipped={Skipped}.",
                    summary.OabsProcessed,
                    summary.PublicationsFetched,
                    summary.PublicationsInserted,
                    summary.PublicationsSkipped);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Unhandled failure in DJEN background sync tick.");
            }
        }
    }
}
