using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Globalization;
using System.Security.Claims;
using System.Text;
using JwtRegisteredClaimNames = Microsoft.IdentityModel.JsonWebTokens.JwtRegisteredClaimNames;

namespace MelloSilveiraTools.WebApi.Authentication.Services;

/// <summary>
/// Service that handles an encrypted and signed JSON Web Token (JWE) carrying user identity (<c>sub</c>),
/// optional active tenant context (<c>company_id</c>, <c>company_role</c>), MFA verification state (<c>mfa_verified</c>),
/// and token purpose (<c>access</c> or <c>mfa_challenge</c>).
/// Authorization privileges (including superuser status, active-account checks, and live memberships)
/// are always verified against PostgreSQL rather than trusted solely from token claims.
/// </summary>
/// <remarks>
/// The configured <see cref="JwtSettings.EncryptionKey"/> is consumed as UTF-8 bytes and used to wrap the
/// content-encryption key with AES-256 KW. The underlying AES-256 algorithm therefore requires a key of
/// exactly 32 bytes (256 bits) in UTF-8.
/// </remarks>
/// <param name="timeProvider">Mandatory time provider used for timestamping and token lifetime validation.</param>
/// <param name="settings">JWT settings carrying the signing key, encryption key, issuer, audience and lifetime configuration.</param>
public class AuthenticationJweTokenService(TimeProvider timeProvider, JwtSettings settings) : IAuthenticationTokenService
{
    private static readonly TimeSpan MfaChallengeLifetime = TimeSpan.FromMinutes(5);
    private static readonly JsonWebTokenHandler _handler = new();

    private readonly SigningCredentials _signingCredentials = new(CreateSecurityKey(settings.SigningKey, settings.SecurityKeyType), SecurityAlgorithms.HmacSha256);
    private readonly EncryptingCredentials _encryptingCredentials = new(CreateSecurityKey(settings.EncryptionKey, settings.SecurityKeyType), SecurityAlgorithms.Aes256KW, SecurityAlgorithms.Aes256CbcHmacSha512);
    private readonly TokenValidationParameters _validationParameters = BuildTokenValidationParameters(timeProvider, settings);

    /// <inheritdoc/>
    public AuthenticationToken Generate(long userIdentifier) => Generate(userIdentifier.ToString(CultureInfo.InvariantCulture));

    /// <inheritdoc/>
    public AuthenticationToken Generate(string userIdentifier)
        => GenerateTokenCore(
            userIdentifier,
            companyId: null,
            companyRole: null,
            mfaVerified: false,
            purpose: AuthClaimNames.PurposeAccess,
            lifetime: TimeSpan.FromMinutes(settings.TokenExperitationTimeInMinutes),
            requiresMfa: false);

    /// <inheritdoc/>
    public AuthenticationToken GenerateAccessToken(long userIdentifier, long? companyId, string? companyRole, bool mfaVerified)
        => GenerateTokenCore(
            userIdentifier.ToString(CultureInfo.InvariantCulture),
            companyId,
            companyRole,
            mfaVerified,
            purpose: AuthClaimNames.PurposeAccess,
            lifetime: TimeSpan.FromMinutes(settings.TokenExperitationTimeInMinutes),
            requiresMfa: false);

    /// <inheritdoc/>
    public AuthenticationToken GenerateMfaChallengeToken(long userIdentifier, long? companyId, string? companyRole)
        => GenerateTokenCore(
            userIdentifier.ToString(CultureInfo.InvariantCulture),
            companyId,
            companyRole,
            mfaVerified: false,
            purpose: AuthClaimNames.PurposeMfaChallenge,
            lifetime: MfaChallengeLifetime,
            requiresMfa: true);

    /// <inheritdoc/>
    public async Task<AuthenticationToken> RefreshAsync(string token)
    {
        ValidatedTokenClaims? claims = await ValidateAndReadClaimsAsync(token).ConfigureAwait(false);
        if (claims is null)
            throw new SecurityTokenException("Invalid token during refresh.");

        if (string.Equals(claims.Purpose, AuthClaimNames.PurposeMfaChallenge, StringComparison.Ordinal))
            throw new SecurityTokenException("MFA challenge tokens cannot be refreshed into access tokens.");

        return GenerateTokenCore(
            claims.Subject,
            claims.CompanyId,
            claims.CompanyRole,
            claims.MfaVerified,
            purpose: AuthClaimNames.PurposeAccess,
            lifetime: TimeSpan.FromMinutes(settings.TokenExperitationTimeInMinutes),
            requiresMfa: false);
    }

    /// <inheritdoc/>
    public async Task<bool> IsValidAsync(string token)
    {
        TokenValidationResult result = await ValidateTokenAsync(token).ConfigureAwait(false);
        return result.IsValid;
    }

    /// <inheritdoc/>
    public async Task<string?> GetValidatedSubjectAsync(string token)
    {
        TokenValidationResult result = await ValidateTokenAsync(token).ConfigureAwait(false);
        return !result.IsValid || result.SecurityToken is not JsonWebToken jwt || string.IsNullOrWhiteSpace(jwt.Subject) ? null : jwt.Subject;
    }

    /// <inheritdoc/>
    public async Task<ValidatedTokenClaims?> ValidateAndReadClaimsAsync(string token)
    {
        TokenValidationResult result = await ValidateTokenAsync(token).ConfigureAwait(false);
        if (!result.IsValid || result.SecurityToken is not JsonWebToken jwt || string.IsNullOrWhiteSpace(jwt.Subject))
            return null;

        long? companyId = null;
        if (jwt.TryGetPayloadValue(AuthClaimNames.CompanyId, out string? rawCompanyId)
            && long.TryParse(rawCompanyId, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsedCompanyId)
            && parsedCompanyId > 0L)
        {
            companyId = parsedCompanyId;
        }

        string? companyRole = jwt.TryGetPayloadValue(AuthClaimNames.CompanyRole, out string? rawRole) && !string.IsNullOrWhiteSpace(rawRole)
            ? rawRole
            : null;

        bool mfaVerified = jwt.TryGetPayloadValue(AuthClaimNames.MfaVerified, out string? rawMfaVerified)
            && string.Equals(rawMfaVerified, "true", StringComparison.OrdinalIgnoreCase);

        string? purpose = jwt.TryGetPayloadValue(AuthClaimNames.Purpose, out string? rawPurpose) && !string.IsNullOrWhiteSpace(rawPurpose)
            ? rawPurpose
            : AuthClaimNames.PurposeAccess;

        return new ValidatedTokenClaims(jwt.Subject, companyId, companyRole, mfaVerified, purpose);
    }

    private AuthenticationToken GenerateTokenCore(
        string userIdentifier,
        long? companyId,
        string? companyRole,
        bool mfaVerified,
        string purpose,
        TimeSpan lifetime,
        bool requiresMfa)
    {
        DateTimeOffset utcNow = timeProvider.GetUtcNow();
        DateTimeOffset expiresOn = utcNow.Add(lifetime);

        List<Claim> claims =
        [
            new Claim(JwtRegisteredClaimNames.Sub, userIdentifier),
            new Claim(JwtRegisteredClaimNames.Iat, utcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64),
            new Claim(AuthClaimNames.MfaVerified, mfaVerified ? "true" : "false"),
            new Claim(AuthClaimNames.Purpose, purpose)
        ];

        if (companyId.HasValue)
            claims.Add(new Claim(AuthClaimNames.CompanyId, companyId.Value.ToString(CultureInfo.InvariantCulture)));

        if (!string.IsNullOrWhiteSpace(companyRole))
            claims.Add(new Claim(AuthClaimNames.CompanyRole, companyRole));

        SecurityTokenDescriptor descriptor = new()
        {
            Subject = new ClaimsIdentity(claims),
            Audience = settings.Audience,
            Issuer = settings.Issuer,
            IssuedAt = utcNow.UtcDateTime,
            NotBefore = utcNow.UtcDateTime,
            Expires = expiresOn.UtcDateTime,
            SigningCredentials = _signingCredentials,
            EncryptingCredentials = _encryptingCredentials
        };

        string token = _handler.CreateToken(descriptor);
        return new AuthenticationToken(token, expiresOn, requiresMfa);
    }

    private Task<TokenValidationResult> ValidateTokenAsync(string token) => _handler.ValidateTokenAsync(token, _validationParameters);

    /// <summary>
    /// Builds the <see cref="TokenValidationParameters"/> used to validate tokens based on the supplied settings and system time.
    /// </summary>
    /// <param name="jwtSettings">JWT configuration settings.</param>
    /// <returns>Configured <see cref="TokenValidationParameters"/> instance.</returns>
    public static TokenValidationParameters BuildTokenValidationParameters(JwtSettings jwtSettings)
        => BuildTokenValidationParameters(TimeProvider.System, jwtSettings);

    /// <summary>
    /// Builds the <see cref="TokenValidationParameters"/> used to validate tokens based on the supplied time provider and settings.
    /// </summary>
    /// <param name="timeProvider">Mandatory time provider used inside the lifetime validator delegate.</param>
    /// <param name="jwtSettings">JWT configuration settings.</param>
    /// <returns>Configured <see cref="TokenValidationParameters"/> instance.</returns>
    public static TokenValidationParameters BuildTokenValidationParameters(TimeProvider timeProvider, JwtSettings jwtSettings)
    {
        TimeSpan clockSkew = TimeSpan.FromSeconds(jwtSettings.ClockSkewInSeconds);
        return new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtSettings.Audience,
            RequireExpirationTime = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ClockSkew = clockSkew,
            LifetimeValidator = (DateTime? notBefore, DateTime? expires, SecurityToken _, TokenValidationParameters _) =>
            {
                DateTime utcNow = timeProvider.GetUtcNow().UtcDateTime;
                if (notBefore.HasValue && utcNow.Add(clockSkew) < notBefore.Value)
                    return false;

                if (expires.HasValue && utcNow.Subtract(clockSkew) > expires.Value)
                    return false;

                return expires.HasValue;
            },
            TokenDecryptionKey = CreateSecurityKey(jwtSettings.EncryptionKey, jwtSettings.SecurityKeyType),
            IssuerSigningKey = CreateSecurityKey(jwtSettings.SigningKey, jwtSettings.SecurityKeyType),
        };
    }

    private static SecurityKey CreateSecurityKey(string key, SecurityKeyType securityKeyType) => securityKeyType switch
    {
        SecurityKeyType.Symmetric => new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
        _ => throw new ArgumentOutOfRangeException(nameof(securityKeyType))
    };
}
