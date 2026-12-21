using MelloSilveiraTools.WebApi.Authentication;
using MelloSilveiraTools.WebApi.Authentication.Services;
using Microsoft.IdentityModel.Tokens;

namespace UnitTests.WebApi.Authentication;

public class AuthenticationJweTokenServiceTests
{
    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private static JwtSettings CreateValidSettings(int expirationMinutes = 30, int clockSkewSeconds = 5) => new()
    {
        Issuer = "https://tools.mellosilveira.test",
        Audience = "tools-api-clients",
        EncryptionKey = "12345678901234567890123456789012",
        SigningKey = "super-secret-signing-key-32-bytes!",
        ClockSkewInSeconds = clockSkewSeconds,
        SecurityKeyType = SecurityKeyType.Symmetric,
        TokenExperitationTimeInMinutes = expirationMinutes
    };

    [Fact]
    public async Task Generate_And_IsValidAsync_WithLongAndStringIdentifiers_ProducesValidJweToken()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        FixedTimeProvider timeProvider = new(now);
        JwtSettings settings = CreateValidSettings(expirationMinutes: 20);
        AuthenticationJweTokenService service = new(timeProvider, settings);

        AuthenticationToken numericToken = service.Generate(42L);
        AuthenticationToken stringToken = service.Generate("user-abc");

        Assert.False(string.IsNullOrWhiteSpace(numericToken.Value));
        Assert.Equal(now.AddMinutes(20), numericToken.ExpiresOn);
        Assert.False(string.IsNullOrWhiteSpace(stringToken.Value));
        Assert.Equal(5, stringToken.Value.Split('.').Length);

        Assert.True(await service.IsValidAsync(numericToken.Value));
        Assert.True(await service.IsValidAsync(stringToken.Value));
    }

    [Fact]
    public async Task RefreshAsync_ValidToken_IssuesNewTokenWithSameSubject()
    {
        DateTimeOffset t0 = DateTimeOffset.UtcNow;
        FixedTimeProvider timeProvider = new(t0);
        JwtSettings settings = CreateValidSettings();
        AuthenticationJweTokenService service = new(timeProvider, settings);

        AuthenticationToken original = service.Generate(999L);
        AuthenticationToken refreshed = await service.RefreshAsync(original.Value);

        Assert.False(string.IsNullOrWhiteSpace(refreshed.Value));
        Assert.True(await service.IsValidAsync(refreshed.Value));
    }

    [Fact]
    public async Task IsValidAsync_And_RefreshAsync_ExpiredOrTamperedToken_ReturnsFalseAndThrows()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        FixedTimeProvider timeProvider = new(now);
        JwtSettings expiredSettings = CreateValidSettings(expirationMinutes: -10, clockSkewSeconds: 0);
        AuthenticationJweTokenService expiredService = new(timeProvider, expiredSettings);

        AuthenticationToken expiredToken = expiredService.Generate("user-1");

        Assert.False(await expiredService.IsValidAsync(expiredToken.Value));
        await Assert.ThrowsAsync<SecurityTokenException>(() => expiredService.RefreshAsync(expiredToken.Value));
        await Assert.ThrowsAsync<SecurityTokenException>(() => expiredService.RefreshAsync("not-a-valid-jwt"));
    }

    [Fact]
    public async Task RefreshAsync_WhenTokenHasNoSubject_ThrowsSecurityTokenException()
    {
        JwtSettings settings = CreateValidSettings();
        AuthenticationJweTokenService service = new(TimeProvider.System, settings);

        SymmetricSecurityKey signingKey = new(System.Text.Encoding.UTF8.GetBytes(settings.SigningKey));
        SymmetricSecurityKey encKey = new(System.Text.Encoding.UTF8.GetBytes(settings.EncryptionKey));
        Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler handler = new();

        SecurityTokenDescriptor descriptor = new()
        {
            Audience = settings.Audience,
            Issuer = settings.Issuer,
            Expires = DateTime.UtcNow.AddMinutes(10),
            SigningCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256),
            EncryptingCredentials = new EncryptingCredentials(encKey, SecurityAlgorithms.Aes256KW, SecurityAlgorithms.Aes256CbcHmacSha512)
        };

        string tokenWithoutSubject = handler.CreateToken(descriptor);

        SecurityTokenException ex = await Assert.ThrowsAsync<SecurityTokenException>(() => service.RefreshAsync(tokenWithoutSubject));
        Assert.Equal("Invalid token during refresh.", ex.Message);
    }

    [Fact]
    public async Task GenerateAccessToken_And_ValidateAndReadClaimsAsync_RoundTripsTenantAndMfaClaims()
    {
        DateTimeOffset now = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        FixedTimeProvider timeProvider = new(now);
        JwtSettings settings = CreateValidSettings(expirationMinutes: 45);
        AuthenticationJweTokenService service = new(timeProvider, settings);

        AuthenticationToken token = service.GenerateAccessToken(userIdentifier: 77L, companyId: 12L, companyRole: "admin", mfaVerified: true);
        ValidatedTokenClaims? claims = await service.ValidateAndReadClaimsAsync(token.Value);

        Assert.False(token.RequiresMfa);
        Assert.Equal(now.AddMinutes(45), token.ExpiresOn);
        Assert.NotNull(claims);
        Assert.Equal("77", claims.Subject);
        Assert.Equal(12L, claims.CompanyId);
        Assert.Equal("admin", claims.CompanyRole);
        Assert.True(claims.MfaVerified);
        Assert.Equal(AuthClaimNames.PurposeAccess, claims.Purpose);

        AuthenticationToken refreshed = await service.RefreshAsync(token.Value);
        ValidatedTokenClaims? refreshedClaims = await service.ValidateAndReadClaimsAsync(refreshed.Value);
        Assert.NotNull(refreshedClaims);
        Assert.Equal("77", refreshedClaims.Subject);
        Assert.Equal(12L, refreshedClaims.CompanyId);
        Assert.Equal("admin", refreshedClaims.CompanyRole);
        Assert.True(refreshedClaims.MfaVerified);
        Assert.Equal(AuthClaimNames.PurposeAccess, refreshedClaims.Purpose);
    }

    [Fact]
    public async Task GenerateMfaChallengeToken_IssuesFiveMinuteChallenge_And_RejectsRefresh()
    {
        DateTimeOffset now = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        FixedTimeProvider timeProvider = new(now);
        JwtSettings settings = CreateValidSettings(expirationMinutes: 60);
        AuthenticationJweTokenService service = new(timeProvider, settings);

        AuthenticationToken challenge = service.GenerateMfaChallengeToken(userIdentifier: 55L, companyId: 9L, companyRole: "socio");
        ValidatedTokenClaims? claims = await service.ValidateAndReadClaimsAsync(challenge.Value);

        Assert.True(challenge.RequiresMfa);
        Assert.Equal(now.AddMinutes(5), challenge.ExpiresOn);
        Assert.NotNull(claims);
        Assert.Equal("55", claims.Subject);
        Assert.Equal(9L, claims.CompanyId);
        Assert.Equal("socio", claims.CompanyRole);
        Assert.False(claims.MfaVerified);
        Assert.Equal(AuthClaimNames.PurposeMfaChallenge, claims.Purpose);

        SecurityTokenException ex = await Assert.ThrowsAsync<SecurityTokenException>(() => service.RefreshAsync(challenge.Value));
        Assert.Contains("MFA challenge", ex.Message);
    }

    [Fact]
    public async Task ValidateAndReadClaimsAsync_WithExpiredOrInvalidToken_ReturnsNull()
    {
        DateTimeOffset now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        FixedTimeProvider timeProvider = new(now);
        JwtSettings expiredSettings = CreateValidSettings(expirationMinutes: -5, clockSkewSeconds: 0);
        AuthenticationJweTokenService expiredService = new(timeProvider, expiredSettings);

        AuthenticationToken expiredToken = expiredService.GenerateAccessToken(10L, companyId: 1L, companyRole: "advogado", mfaVerified: false);

        Assert.Null(await expiredService.ValidateAndReadClaimsAsync(expiredToken.Value));
        Assert.Null(await expiredService.ValidateAndReadClaimsAsync("malformed-token"));
    }

    [Fact]
    public void BuildTokenValidationParameters_WithUnsupportedSecurityKeyType_ThrowsArgumentOutOfRangeException()
    {
        JwtSettings invalidSettings = CreateValidSettings() with { SecurityKeyType = (SecurityKeyType)999 };

        Assert.Throws<ArgumentOutOfRangeException>(() => AuthenticationJweTokenService.BuildTokenValidationParameters(invalidSettings));
    }

    [Fact]
    public async Task BuildTokenValidationParameters_UsesInjectedTimeProviderForLifetimeValidation()
    {
        DateTimeOffset fixedPast = new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
        FixedTimeProvider pastTimeProvider = new(fixedPast);
        JwtSettings settings = CreateValidSettings(expirationMinutes: 10, clockSkewSeconds: 0);
        AuthenticationJweTokenService pastService = new(pastTimeProvider, settings);

        AuthenticationToken token = pastService.Generate(123L);
        Assert.True(await pastService.IsValidAsync(token.Value));

        FixedTimeProvider afterExpiry = new(fixedPast.AddMinutes(11));
        AuthenticationJweTokenService expiredService = new(afterExpiry, settings);
        Assert.False(await expiredService.IsValidAsync(token.Value));
    }
}
