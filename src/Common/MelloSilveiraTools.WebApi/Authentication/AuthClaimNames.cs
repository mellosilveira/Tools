namespace MelloSilveiraTools.WebApi.Authentication;

/// <summary>
/// Canonical JWT/JWE claim names and token purpose values used across authentication, multi-tenancy, and MFA flows.
/// </summary>
public static class AuthClaimNames
{
    /// <summary>
    /// Claim identifying the active tenant company (<c>companies.id</c>).
    /// </summary>
    public const string CompanyId = "company_id";

    /// <summary>
    /// Claim identifying the user's role inside the active tenant company.
    /// </summary>
    public const string CompanyRole = "company_role";

    /// <summary>
    /// Boolean-string claim (<c>"true"</c>/<c>"false"</c>) indicating whether the session completed MFA verification.
    /// </summary>
    public const string MfaVerified = "mfa_verified";

    /// <summary>
    /// Claim describing the intended purpose of the token (e.g., <see cref="PurposeAccess"/> or <see cref="PurposeMfaChallenge"/>).
    /// </summary>
    public const string Purpose = "purpose";

    /// <summary>
    /// Standard authenticated access token purpose.
    /// </summary>
    public const string PurposeAccess = "access";

    /// <summary>
    /// Short-lived intermediate token issued after primary credential verification when MFA is enabled.
    /// </summary>
    public const string PurposeMfaChallenge = "mfa_challenge";
}
