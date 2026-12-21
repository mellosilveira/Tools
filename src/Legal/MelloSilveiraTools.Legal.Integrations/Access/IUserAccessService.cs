using MelloSilveiraTools.Core.Models;

namespace MelloSilveiraTools.Legal.Integrations.Access;

/// <summary>
/// Transactional user access management service ported from the <c>setUserAccess</c> edge function.
/// Coordinates <c>company_memberships</c>, <c>user_access_levels</c>, <c>clients.portal_user_id</c>,
/// and <c>audit_logs</c> inside a single ACID PostgreSQL transaction.
/// </summary>
public interface IUserAccessService
{
    /// <summary>
    /// Updates a user's membership role, status, permissions, confidentiality tiers, and optional
    /// <c>ClientPortal</c> client link atomically within a database transaction.
    /// </summary>
    /// <param name="request">Access update parameters.</param>
    /// <param name="actorUserId">Identifier of the administrator performing the change.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>Updated access snapshot.</returns>
    Task<Result<SetUserAccessResponse>> SetUserAccessAsync(
        SetUserAccessRequest request,
        long actorUserId,
        CancellationToken cancellationToken = default);
}
