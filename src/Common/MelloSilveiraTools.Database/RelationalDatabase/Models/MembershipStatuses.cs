namespace MelloSilveiraTools.Database.RelationalDatabase.Models;

/// <summary>
/// Canonical membership lifecycle statuses permitted by the <c>ck_company_memberships_status</c> constraint
/// on the <c>company_memberships</c> table.
/// </summary>
public static class MembershipStatuses
{
    /// <summary>
    /// Membership awaiting tenant administrator approval.
    /// </summary>
    public const string PendingApproval = "pending_approval";

    /// <summary>
    /// Active membership granting access to the associated company tenant.
    /// </summary>
    public const string Active = "active";

    /// <summary>
    /// Suspended membership blocked from tenant access.
    /// </summary>
    public const string Suspended = "suspended";
}
