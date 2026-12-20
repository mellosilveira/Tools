namespace MelloSilveiraTools.WebApi.Authentication;

/// <summary>
/// Represents public identity, tenant context, MFA, and privilege metadata for the currently authenticated caller.
/// </summary>
/// <param name="UserId">Unique database identifier of the authenticated user.</param>
/// <param name="Username">Unique username of the authenticated user.</param>
/// <param name="IsSuperuser">Whether the authenticated user currently holds superuser privileges.</param>
/// <param name="Email">Optional email address of the authenticated user.</param>
/// <param name="EmailVerified">Whether <paramref name="Email"/> has been verified.</param>
/// <param name="Status">Current account lifecycle status.</param>
/// <param name="FullName">Optional display full name.</param>
/// <param name="AvatarUrl">Optional avatar image URL.</param>
/// <param name="ActiveCompanyId">Active company tenant identifier resolved for the current session, if any.</param>
/// <param name="ActiveCompanyRole">User's active role within <paramref name="ActiveCompanyId"/>, if any.</param>
/// <param name="MfaVerified">Whether the current JWE session completed MFA verification.</param>
/// <param name="MfaEnabled">Whether the user currently has TOTP MFA enabled.</param>
public sealed record CurrentUserInfo(
    long UserId,
    string Username,
    bool IsSuperuser,
    string? Email = null,
    bool EmailVerified = false,
    string Status = "active",
    string? FullName = null,
    string? AvatarUrl = null,
    long? ActiveCompanyId = null,
    string? ActiveCompanyRole = null,
    bool MfaVerified = false,
    bool MfaEnabled = false);
