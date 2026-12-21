namespace MelloSilveiraTools.WebApi.Authentication;

/// <summary>
/// Strongly-typed claims extracted from a validated and decrypted JWE token.
/// </summary>
/// <param name="Subject">Authenticated subject identifier (<c>sub</c> claim).</param>
/// <param name="CompanyId">Optional active company tenant identifier embedded in the token.</param>
/// <param name="CompanyRole">Optional active company role embedded in the token.</param>
/// <param name="MfaVerified">Whether the session completed MFA verification.</param>
/// <param name="Purpose">Token purpose claim (e.g., <see cref="AuthClaimNames.PurposeAccess"/> or <see cref="AuthClaimNames.PurposeMfaChallenge"/>).</param>
public sealed record ValidatedTokenClaims(
    string Subject,
    long? CompanyId,
    string? CompanyRole,
    bool MfaVerified,
    string? Purpose);
