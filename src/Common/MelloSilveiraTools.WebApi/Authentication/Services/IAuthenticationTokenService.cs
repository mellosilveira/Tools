namespace MelloSilveiraTools.WebApi.Authentication.Services;

/// <summary>
/// Service that handles an authentication token carrying only user identity (<c>sub</c>),
/// keeping authorization privileges (such as superuser status) strictly server- and database-backed.
/// </summary>
public interface IAuthenticationTokenService
{
    /// <summary>
    /// Generates a new authentication token for the supplied numeric user identifier.
    /// </summary>
    /// <param name="userIdentifier">Numeric identifier of the subject the token is being issued for.</param>
    AuthenticationToken Generate(long userIdentifier);

    /// <summary>
    /// Generates a new authentication token for the supplied user identifier.
    /// </summary>
    /// <param name="userIdentifier">Identifier of the subject the token is being issued for.</param>
    AuthenticationToken Generate(string userIdentifier);

    /// <summary>
    /// Validates the given token and, if valid, issues a new token for the same subject.
    /// </summary>
    /// <param name="token">The previously issued token to be validated and refreshed.</param>
    /// <exception cref="Microsoft.IdentityModel.Tokens.SecurityTokenException">
    /// Thrown when <paramref name="token"/> is invalid, expired, tampered with, or does not contain a usable subject claim.
    /// </exception>
    Task<AuthenticationToken> RefreshAsync(string token);

    /// <summary>
    /// Returns whether the supplied token passes all validation parameters.
    /// </summary>
    /// <param name="token">The token to be validated.</param>
    /// <remarks>
    /// This method does not throw on validation failure: any validation error is captured and the method returns <c>false</c>.
    /// </remarks>
    Task<bool> IsValidAsync(string token);

    /// <summary>
    /// Validates and decrypts the supplied token and returns its subject (<c>sub</c>) claim,
    /// or <see langword="null"/> if the token is invalid, expired, or has no subject.
    /// </summary>
    /// <param name="token">The encrypted JWE token to validate.</param>
    /// <returns>The subject identifier if valid; otherwise <see langword="null"/>.</returns>
    Task<string?> GetValidatedSubjectAsync(string token);

    /// <summary>
    /// Generates a signed and encrypted access JWE token carrying optional tenant and MFA claims.
    /// </summary>
    /// <param name="userIdentifier">Numeric identifier of the authenticated user.</param>
    /// <param name="companyId">Optional active tenant company identifier.</param>
    /// <param name="companyRole">Optional role held by the user within <paramref name="companyId"/>.</param>
    /// <param name="mfaVerified">Whether this session completed MFA verification.</param>
    /// <returns>The issued <see cref="AuthenticationToken"/>.</returns>
    AuthenticationToken GenerateAccessToken(long userIdentifier, long? companyId, string? companyRole, bool mfaVerified)
        => Generate(userIdentifier);

    /// <summary>
    /// Generates a short-lived (5-minute) MFA challenge JWE token carrying <c>purpose = "mfa_challenge"</c>.
    /// </summary>
    /// <param name="userIdentifier">Numeric identifier of the user who passed primary credential verification.</param>
    /// <param name="companyId">Optional target tenant company identifier to preserve after MFA completion.</param>
    /// <param name="companyRole">Optional target company role to preserve after MFA completion.</param>
    /// <returns>The issued challenge <see cref="AuthenticationToken"/> with <see cref="AuthenticationToken.RequiresMfa"/> set to <see langword="true"/>.</returns>
    AuthenticationToken GenerateMfaChallengeToken(long userIdentifier, long? companyId, string? companyRole)
        => throw new NotSupportedException($"{GetType().Name} does not support MFA challenge tokens.");

    /// <summary>
    /// Validates and decrypts the supplied token and extracts all identity, tenant, MFA, and purpose claims.
    /// </summary>
    /// <param name="token">The encrypted JWE token to validate.</param>
    /// <returns>Extracted <see cref="ValidatedTokenClaims"/> when valid; otherwise <see langword="null"/>.</returns>
    async Task<ValidatedTokenClaims?> ValidateAndReadClaimsAsync(string token)
    {
        string? subject = await GetValidatedSubjectAsync(token).ConfigureAwait(false);
        return string.IsNullOrWhiteSpace(subject)
            ? null
            : new ValidatedTokenClaims(subject, CompanyId: null, CompanyRole: null, MfaVerified: false, Purpose: AuthClaimNames.PurposeAccess);
    }
}
