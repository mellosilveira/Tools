using MelloSilveiraTools.Core.ResiliencePipelines;
using MelloSilveiraTools.WebApi.Authentication.External;
using MelloSilveiraTools.WebApi.Infrastructure.ResiliencePipelines;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Polly;
using System.Security.Cryptography;

namespace UnitTests.WebApi.Authentication;

public sealed class AppleExternalAuthProviderTests
{
    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    [Fact]
    public async Task GenerateClientSecretJwt_ProducesValidEs256JwtWithAppleClaimsAnd180DayLifetime()
    {
        DateTimeOffset now = new(2026, 12, 20, 10, 30, 0, TimeSpan.Zero);
        FixedTimeProvider timeProvider = new(now);

        using ECDsa ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        string privateKeyPem = ecdsa.ExportPkcs8PrivateKeyPem();
        string publicKeyPem = ecdsa.ExportSubjectPublicKeyInfoPem();

        AppleProviderSettings settings = new()
        {
            TeamId = "TEAM123456",
            KeyId = "KEY9876543",
            ClientId = "com.mellosilveira.tools.web",
            PrivateKeyP8 = privateKeyPem
        };

        ResiliencePipelineSettings resilienceSettings = new()
        {
            BackoffType = DelayBackoffType.Constant,
            DelayInMilliseconds = 1,
            MaxRetryAttempts = 1,
            UseJitter = false
        };
        ApiServiceAgentResiliencePipeline resiliencePipeline = new(NullLogger<ApiServiceAgentResiliencePipeline>.Instance, resilienceSettings);
        using HttpClient httpClient = new();
        AppleExternalAuthProvider provider = new(settings, timeProvider, httpClient, resiliencePipeline);

        string jwtString = provider.GenerateClientSecretJwt();

        JsonWebTokenHandler handler = new();
        JsonWebToken jwt = handler.ReadJsonWebToken(jwtString);

        Assert.Equal("ES256", jwt.Alg);
        Assert.Equal("KEY9876543", jwt.Kid);
        Assert.Equal("TEAM123456", jwt.Issuer);
        Assert.Equal("com.mellosilveira.tools.web", jwt.Subject);
        Assert.Contains("https://appleid.apple.com", jwt.Audiences);

        long expectedIat = now.ToUnixTimeSeconds();
        long expectedMaxExp = now.AddDays(180).ToUnixTimeSeconds();
        Assert.Equal(expectedIat, new DateTimeOffset(jwt.IssuedAt, TimeSpan.Zero).ToUnixTimeSeconds());
        long actualExp = new DateTimeOffset(jwt.ValidTo, TimeSpan.Zero).ToUnixTimeSeconds();
        Assert.True(actualExp > expectedIat && actualExp <= expectedMaxExp);
        Assert.Equal(expectedMaxExp, actualExp);

        // Cryptographically validate signature using the matching public P-256 key
        using ECDsa publicEcdsa = ECDsa.Create();
        publicEcdsa.ImportFromPem(publicKeyPem);
        TokenValidationResult validation = await handler.ValidateTokenAsync(jwtString, new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = "TEAM123456",
            ValidateAudience = true,
            ValidAudience = "https://appleid.apple.com",
            ValidateLifetime = false,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new ECDsaSecurityKey(publicEcdsa) { KeyId = "KEY9876543" }
        });

        Assert.True(validation.IsValid);

        string authUrl = provider.BuildAuthorizationUrl(new ExternalAuthorizationRequest("https://app.test/callback", "state-1", "challenge-1"));
        Assert.Contains("response_mode=form_post", authUrl, StringComparison.Ordinal);
        Assert.Contains("response_type=code", authUrl, StringComparison.Ordinal);
    }
}
