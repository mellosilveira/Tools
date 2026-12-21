using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Core.Services.Encryption;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.WebApi;
using MelloSilveiraTools.WebApi.Application.Endpoints;
using MelloSilveiraTools.WebApi.Authentication;
using MelloSilveiraTools.WebApi.Authentication.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;

namespace UnitTests.WebApi.Authentication;

public sealed class TotpServiceTests
{
    private const string Rfc6238Base32Secret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ"; // ASCII "12345678901234567890"

    private sealed class MutableTimeProvider(DateTimeOffset initialUtcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = initialUtcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void SetUtcNow(DateTimeOffset utcNow) => _utcNow = utcNow;
    }

    private static JwtSettings CreateJwtSettings() => new()
    {
        Issuer = "MelloSilveiraTools.Tests",
        Audience = "MelloSilveiraTools.Clients",
        EncryptionKey = "12345678901234567890123456789012",
        SigningKey = "super-secret-signing-key-32-bytes!",
        ClockSkewInSeconds = 5,
        SecurityKeyType = SecurityKeyType.Symmetric,
        TokenExperitationTimeInMinutes = 30
    };

    [Theory]
    [InlineData(59L, "287082")]
    [InlineData(1111111109L, "081804")]
    [InlineData(1111111111L, "050471")]
    [InlineData(1234567890L, "005924")]
    [InlineData(2000000000L, "279037")]
    public void VerifyCode_MatchesOfficialRfc6238Sha1TestVectors(long unixSeconds, string expectedSixDigitCode)
    {
        MutableTimeProvider timeProvider = new(DateTimeOffset.FromUnixTimeSeconds(unixSeconds));
        TotpService service = new(timeProvider, CreateJwtSettings());

        bool valid = service.VerifyCode(Rfc6238Base32Secret, expectedSixDigitCode);

        Assert.True(valid);
    }

    [Fact]
    public void GenerateSecret_And_BuildOtpAuthUri_ProduceValidProvisioningUri()
    {
        MutableTimeProvider timeProvider = new(DateTimeOffset.FromUnixTimeSeconds(1234567890L));
        JwtSettings settings = CreateJwtSettings();
        TotpService service = new(timeProvider, settings);

        string secret = service.GenerateSecret();
        string uri = service.BuildOtpAuthUri("researcher@example.com", secret);

        Assert.Equal(32, secret.Length);
        Assert.DoesNotContain("=", secret);
        Assert.StartsWith("otpauth://totp/", uri, StringComparison.Ordinal);
        Assert.Contains($"secret={secret}", uri, StringComparison.Ordinal);
        Assert.Contains("algorithm=SHA1&digits=6&period=30", uri, StringComparison.Ordinal);
    }

    [Fact]
    public void VerifyCode_AcceptsPlusMinusOneStep_And_RejectsExpiredOrMalformedCodes()
    {
        // At t = 1234567890s, RFC 6238 code is "005924".
        DateTimeOffset baseTime = DateTimeOffset.FromUnixTimeSeconds(1234567890L);
        MutableTimeProvider timeProvider = new(baseTime);
        TotpService service = new(timeProvider, CreateJwtSettings());

        // +30s (code from previous step) -> accepted
        timeProvider.SetUtcNow(baseTime.AddSeconds(30));
        Assert.True(service.VerifyCode(Rfc6238Base32Secret, "005924"));
        Assert.True(service.VerifyCode(Rfc6238Base32Secret, "005 924"));

        // -30s (code from next step) -> accepted
        timeProvider.SetUtcNow(baseTime.AddSeconds(-30));
        Assert.True(service.VerifyCode(Rfc6238Base32Secret, "005924"));

        // +60s (+2 steps) -> rejected
        timeProvider.SetUtcNow(baseTime.AddSeconds(60));
        Assert.False(service.VerifyCode(Rfc6238Base32Secret, "005924"));

        // -60s (-2 steps) -> rejected
        timeProvider.SetUtcNow(baseTime.AddSeconds(-60));
        Assert.False(service.VerifyCode(Rfc6238Base32Secret, "005924"));

        // Malformed codes / invalid Base32 -> rejected
        timeProvider.SetUtcNow(baseTime);
        Assert.False(service.VerifyCode(Rfc6238Base32Secret, "12345"));
        Assert.False(service.VerifyCode(Rfc6238Base32Secret, "abcdef"));
        Assert.False(service.VerifyCode("!!!INVALID!!!", "005924"));
    }

    [Fact]
    public void Encrypt_And_Decrypt_RoundTripsWithAes256Gcm_And_DetectsTampering()
    {
        MutableTimeProvider timeProvider = new(DateTimeOffset.UtcNow);
        TotpService service = new(timeProvider, CreateJwtSettings());
        const string plaintext = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";

        string cipher1 = service.Encrypt(plaintext);
        string cipher2 = service.Encrypt(plaintext);

        Assert.NotEqual(plaintext, cipher1);
        Assert.NotEqual(cipher1, cipher2); // fresh random 12-byte nonce each call
        Assert.Equal(plaintext, service.Decrypt(cipher1));
        Assert.Equal(plaintext, service.Decrypt(cipher2));

        // Tamper one byte of the envelope -> authentication tag must fail
        byte[] raw = Convert.FromBase64String(cipher1);
        raw[^1] ^= 0xFF;
        string tampered = Convert.ToBase64String(raw);
        Assert.ThrowsAny<CryptographicException>(() => service.Decrypt(tampered));

        // Too short payload -> throws CryptographicException
        string shortPayload = Convert.ToBase64String(new byte[10]);
        Assert.Throws<CryptographicException>(() => service.Decrypt(shortPayload));
    }

    [Fact]
    public void RecoveryCodes_EncryptAndConsume_EnforcesSingleUseAndNormalization()
    {
        MutableTimeProvider timeProvider = new(DateTimeOffset.UtcNow);
        TotpService service = new(timeProvider, CreateJwtSettings());

        string[] codes = service.GenerateRecoveryCodes();
        Assert.Equal(8, codes.Length);
        Assert.Equal(8, codes.Distinct(StringComparer.Ordinal).Count());
        Assert.All(codes, c => Assert.Matches("^[A-Z2-9]{4}-[A-Z2-9]{4}$", c));

        string encrypted = service.EncryptRecoveryCodes(codes);
        Assert.DoesNotContain(codes[0], encrypted, StringComparison.Ordinal);

        // Wrong code rejected without mutating payload
        Assert.False(service.TryConsumeRecoveryCode(encrypted, "ZZZZ-ZZZZ", out string unchanged));
        Assert.Equal(encrypted, unchanged);

        // First use succeeds (even lowercase without hyphen)
        string normalizedCandidate = codes[0].Replace("-", string.Empty, StringComparison.Ordinal).ToLowerInvariant();
        Assert.True(service.TryConsumeRecoveryCode(encrypted, normalizedCandidate, out string updated));
        Assert.NotEqual(encrypted, updated);

        // Replay of the exact same recovery code is rejected
        Assert.False(service.TryConsumeRecoveryCode(updated, codes[0], out string _));

        // Another unused recovery code still succeeds
        Assert.True(service.TryConsumeRecoveryCode(updated, codes[1], out string _));
    }

    [Fact]
    public async Task MfaDisableEndpoint_RequiresValidTotpCodeOrPassword_AndDisablesMfa()
    {
        // Use current UTC time for JWE Bearer validation (JwtBearer validates against system clock)
        // and compute the active 6-digit TOTP code for RFC 6238 secret via TotpService verification steps.
        DateTimeOffset now = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        MutableTimeProvider timeProvider = new(now);
        JwtSettings jwtSettings = CreateJwtSettings();
        TotpService totpService = new(timeProvider, jwtSettings);
        AuthenticationJweTokenService tokenService = new(timeProvider, jwtSettings);
        string validTotpCode = ComputeSixDigitTotp(Rfc6238Base32Secret, now);

        UserEntity user = new()
        {
            Id = 42L,
            Username = "alice",
            PasswordHash = "stored-hash",
            IsActive = true,
            Status = UserStatuses.Active
        };

        UserMfaSettingsEntity mfaState = new()
        {
            Id = 1L,
            UserId = 42L,
            IsEnabled = true,
            TotpSecretEncrypted = totpService.Encrypt(Rfc6238Base32Secret),
            RecoveryCodesEncrypted = totpService.EncryptRecoveryCodes(totpService.GenerateRecoveryCodes()),
            VerifiedAt = now,
            UpdatedAt = now
        };

        Mock<IRepository> repoMock = new();
        repoMock.Setup(r => r.GetAsync<UserEntity>(42L, It.IsAny<CancellationToken>())).ReturnsAsync(() => user);
        repoMock
            .Setup(r => r.GetFirstOrDefaultAsync<UserMfaSettingsEntity, UserMfaSettingsFilter>(
                It.IsAny<UserMfaSettingsFilter>(),
                It.IsAny<SortOrder>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => mfaState);
        repoMock
            .Setup(r => r.TryUpdateAsync(It.IsAny<UserMfaSettingsEntity>(), It.IsAny<CancellationToken>()))
            .Callback<UserMfaSettingsEntity, CancellationToken>((updated, _) => mfaState = updated)
            .ReturnsAsync(true);

        Mock<IEncryptionService> encryptionMock = new();
        encryptionMock.Setup(e => e.IsPasswordValid("correct-pass", "stored-hash")).Returns(true);
        encryptionMock.Setup(e => e.IsPasswordValid("wrong-pass", "stored-hash")).Returns(false);

        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton<TimeProvider>(timeProvider);
        builder.Services.AddSingleton<ICurrentUserProvider, CurrentUserProvider>();
        builder.Services.AddSingleton(repoMock.Object);
        builder.Services.AddSingleton(encryptionMock.Object);
        builder.Services.AddJweAuthentication(jwtSettings);

        await using WebApplication app = builder.Build();
        app.UseWebApiSecurityPipeline(useRateLimiter: false);
        app.MapMfaEndpoints();
        await app.StartAsync();

        string baseUrl = app.Urls.Single();
        using HttpClient client = new() { BaseAddress = new Uri(baseUrl) };
        AuthenticationToken accessToken = tokenService.GenerateAccessToken(42L, companyId: null, companyRole: null, mfaVerified: true);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken.Value);

        // Missing both code and password -> 400
        HttpResponseMessage missingResponse = await client.PostAsJsonAsync("/api/v1/auth/mfa/disable", new MfaDisableRequest());
        Assert.Equal(HttpStatusCode.BadRequest, missingResponse.StatusCode);
        Assert.True(mfaState.IsEnabled);

        // Wrong code and wrong password -> 401
        HttpResponseMessage wrongResponse = await client.PostAsJsonAsync("/api/v1/auth/mfa/disable", new MfaDisableRequest(Code: "999999", Password: "wrong-pass"));
        Assert.Equal(HttpStatusCode.Unauthorized, wrongResponse.StatusCode);
        Assert.True(mfaState.IsEnabled);

        // Valid TOTP code -> 200 and disables MFA
        HttpResponseMessage okTotpResponse = await client.PostAsJsonAsync("/api/v1/auth/mfa/disable", new MfaDisableRequest(Code: validTotpCode));
        Assert.Equal(HttpStatusCode.OK, okTotpResponse.StatusCode);
        Assert.False(mfaState.IsEnabled);
        Assert.Null(mfaState.VerifiedAt);

        // Re-enable and verify password-based disable
        mfaState = mfaState with { IsEnabled = true, VerifiedAt = now };
        HttpResponseMessage okPassResponse = await client.PostAsJsonAsync("/api/v1/auth/mfa/disable", new MfaDisableRequest(Password: "correct-pass"));
        Assert.Equal(HttpStatusCode.OK, okPassResponse.StatusCode);
        Assert.False(mfaState.IsEnabled);

        await app.StopAsync();
    }

    private static string ComputeSixDigitTotp(string base32Secret, DateTimeOffset timestamp)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        List<byte> secret = [];
        int buffer = 0;
        int bitsLeft = 0;
        foreach (char c in base32Secret)
        {
            buffer = (buffer << 5) | alphabet.IndexOf(c);
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                secret.Add((byte)((buffer >> (bitsLeft - 8)) & 0xFF));
                bitsLeft -= 8;
            }
        }

        long counter = timestamp.ToUnixTimeSeconds() / 30;
        byte[] counterBytes = new byte[8];
        System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(counterBytes, counter);
        byte[] secretBytes = [.. secret];
        byte[] hash = HMACSHA1.HashData(secretBytes, counterBytes);
        int offset = hash[^1] & 0x0F;
        int binaryCode = ((hash[offset] & 0x7F) << 24)
            | ((hash[offset + 1] & 0xFF) << 16)
            | ((hash[offset + 2] & 0xFF) << 8)
            | (hash[offset + 3] & 0xFF);
        return (binaryCode % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }
}
