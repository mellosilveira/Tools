using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Legal.Entities;

namespace MelloSilveiraTools.Legal.Integrations.Djen;

/// <summary>
/// Service querying CNJ DJEN official communications and synchronizing monitored OABs
/// into deduplicated <see cref="OfficialPublicationEntity"/> records.
/// </summary>
public interface IDjenSyncService
{
    /// <summary>
    /// Queries the official DJEN communications API with the supplied filter criteria.
    /// </summary>
    /// <param name="request">Query filter payload.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Normalized page of DJEN publications.</returns>
    Task<Result<DjenQueryResponse>> QueryAsync(
        DjenQueryRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Synchronizes a single monitored OAB registration, deduplicates publications, matches existing cases,
    /// and updates <see cref="MonitoredOabEntity.LastSyncedAt"/>.
    /// </summary>
    /// <param name="oab">Monitored OAB record to synchronize.</param>
    /// <param name="startDate">Optional availability start date override.</param>
    /// <param name="endDate">Optional availability end date override.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Synchronization statistics for this OAB.</returns>
    Task<Result<DjenSyncSummary>> SyncMonitoredOabAsync(
        MonitoredOabEntity oab,
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Synchronizes all active monitored OAB registrations belonging to <paramref name="companyId"/>.
    /// </summary>
    /// <param name="companyId">Tenant company identifier.</param>
    /// <param name="startDate">Optional availability start date override.</param>
    /// <param name="endDate">Optional availability end date override.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Aggregated synchronization statistics for the company.</returns>
    Task<Result<DjenSyncSummary>> SyncCompanyOabsAsync(
        long companyId,
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Synchronizes all active monitored OAB registrations across every tenant.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Aggregated synchronization statistics across all processed OABs.</returns>
    Task<DjenSyncSummary> SyncAllActiveOabsAsync(CancellationToken cancellationToken = default);
}
