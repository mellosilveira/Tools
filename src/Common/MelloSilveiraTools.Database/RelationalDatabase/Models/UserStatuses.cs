namespace MelloSilveiraTools.Database.RelationalDatabase.Models;

/// <summary>
/// Canonical account lifecycle statuses permitted by the <c>ck_users_status</c> constraint on the <c>users</c> table.
/// </summary>
public static class UserStatuses
{
    /// <summary>
    /// Account created and awaiting email verification before sign-in or approval.
    /// </summary>
    public const string PendingVerification = "pending_verification";

    /// <summary>
    /// Account verified and awaiting administrator approval.
    /// </summary>
    public const string PendingApproval = "pending_approval";

    /// <summary>
    /// Active account allowed to authenticate and hold tenant context.
    /// </summary>
    public const string Active = "active";

    /// <summary>
    /// Suspended account blocked from authenticating.
    /// </summary>
    public const string Suspended = "suspended";
}
