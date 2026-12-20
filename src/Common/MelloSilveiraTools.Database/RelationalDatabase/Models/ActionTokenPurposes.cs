namespace MelloSilveiraTools.Database.RelationalDatabase.Models;

/// <summary>
/// Canonical single-use action token purposes permitted by the <c>ck_user_action_tokens_purpose</c> constraint
/// on the <c>user_action_tokens</c> table.
/// </summary>
public static class ActionTokenPurposes
{
    /// <summary>
    /// Single-use password reset token.
    /// </summary>
    public const string PasswordReset = "password_reset";

    /// <summary>
    /// Single-use email ownership verification token.
    /// </summary>
    public const string EmailVerification = "email_verification";

    /// <summary>
    /// Single-use invitation token to join a company tenant.
    /// </summary>
    public const string CompanyInvite = "company_invite";

    /// <summary>
    /// Single-use confirmation token for linking an external OAuth/OIDC identity to an existing account.
    /// </summary>
    public const string ExternalLinkConfirmation = "external_link_confirmation";
}
