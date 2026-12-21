using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Core.Services.Email;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.WebApi;
using MelloSilveiraTools.WebApi.Authentication;
using MelloSilveiraTools.WebApi.Authentication.External;
using MelloSilveiraTools.WebApi.Authentication.Services;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Npgsql;
using System.Security.Cryptography;
using System.Text;
using UnitTests.WebApi.Fixtures;

namespace UnitTests.WebApi.Authentication;

public sealed class ExternalAuthServiceTests
{
    private sealed class MutableTimeProvider(DateTimeOffset initialUtcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = initialUtcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);
    }

    private static string ComputeS256Challenge(string verifier)
    {
        byte[] hash = SHA256.HashData(Encoding.ASCII.GetBytes(verifier));
        return Convert.ToBase64String(hash)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    private static FakePostgresQueryServer CreateLookupServer(Dictionary<string, long> links)
        => new((sql, parameters) =>
        {
            string provider = FakePostgresQueryServer.DecodeTextParam(parameters[0]!);
            string subject = FakePostgresQueryServer.DecodeTextParam(parameters[1]!);
            string key = $"{provider}:{subject}";
            object? value = links.TryGetValue(key, out long userId) ? userId : null;
            return new FakePostgresQueryServer.QueryReply(
                [new FakePostgresQueryServer.ColumnDef("find_user_id_by_external_login", 20, 8)],
                [[value]],
                "SELECT 1");
        });

    [Fact]
    public void CreatePkceChallenge_And_TryConsumeState_GeneratesValidS256AndEnforcesSingleUseAndTtl()
    {
        MutableTimeProvider timeProvider = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        using NpgsqlDataSource dataSource = new NpgsqlSlimDataSourceBuilder("Host=127.0.0.1;Port=1;Database=unused;Username=postgres").Build();

        ExternalAuthService service = new(
            [new MockExternalAuthProvider(ExternalAuthProviders.Google, secondaryLinkOnly: false)],
            Mock.Of<IRepository>(),
            new CurrentUserProvider(),
            Mock.Of<IAuthenticationTokenService>(),
            Mock.Of<IActionTokenService>(),
            dataSource,
            timeProvider,
            new ExternalAuthSettings { UseMockProviders = true });

        (string state, string verifier, string challenge) = service.CreatePkceChallenge(ExternalAuthProviders.Google);

        Assert.False(string.IsNullOrWhiteSpace(state));
        Assert.False(string.IsNullOrWhiteSpace(verifier));
        Assert.Equal(ComputeS256Challenge(verifier), challenge);
        Assert.DoesNotContain("+", challenge, StringComparison.Ordinal);
        Assert.DoesNotContain("/", challenge, StringComparison.Ordinal);
        Assert.DoesNotContain("=", challenge, StringComparison.Ordinal);

        // Wrong provider consumes and rejects
        Assert.False(service.TryConsumeState(ExternalAuthProviders.Apple, state, out string _));

        // Fresh state succeeds once and cannot be replayed
        (string state2, string verifier2, string _) = service.CreatePkceChallenge(ExternalAuthProviders.Google);
        Assert.True(service.TryConsumeState(ExternalAuthProviders.Google, state2, out string consumedVerifier));
        Assert.Equal(verifier2, consumedVerifier);
        Assert.False(service.TryConsumeState(ExternalAuthProviders.Google, state2, out string _));

        // Expired state (> 10 minutes) is rejected
        (string state3, string _, string _) = service.CreatePkceChallenge(ExternalAuthProviders.Google);
        timeProvider.Advance(TimeSpan.FromMinutes(10));
        Assert.False(service.TryConsumeState(ExternalAuthProviders.Google, state3, out string _));
    }

    [Fact]
    public void AddExternalAuthentication_HidesOrcidWhenEngineeringDisabled_AndExposesWhenEnabled()
    {
        ExternalAuthSettings mockSettings = new() { UseMockProviders = true };

        ServiceCollection disabledServices = new();
        disabledServices.AddSingleton(TimeProvider.System);
        disabledServices.AddSingleton<ICurrentUserProvider, CurrentUserProvider>();
        disabledServices.AddSingleton(Mock.Of<IRepository>());
        disabledServices.AddSingleton(Mock.Of<IAuthenticationTokenService>());
        disabledServices.AddSingleton(Mock.Of<IActionTokenService>());
        disabledServices.AddSingleton(new NpgsqlSlimDataSourceBuilder("Host=127.0.0.1;Port=1;Database=unused;Username=postgres").Build());
        disabledServices.AddExternalAuthentication(mockSettings, enableEngineering: false);

        using ServiceProvider disabledProvider = disabledServices.BuildServiceProvider();
        using IServiceScope disabledScope = disabledProvider.CreateScope();
        IExternalAuthService disabledAuthService = disabledScope.ServiceProvider.GetRequiredService<IExternalAuthService>();

        Assert.Null(disabledAuthService.GetProvider(ExternalAuthProviders.Orcid));
        Assert.DoesNotContain(disabledAuthService.GetAvailableProviders(), p => p.Name == ExternalAuthProviders.Orcid);

        ServiceCollection enabledServices = new();
        enabledServices.AddSingleton(TimeProvider.System);
        enabledServices.AddSingleton<ICurrentUserProvider, CurrentUserProvider>();
        enabledServices.AddSingleton(Mock.Of<IRepository>());
        enabledServices.AddSingleton(Mock.Of<IAuthenticationTokenService>());
        enabledServices.AddSingleton(Mock.Of<IActionTokenService>());
        enabledServices.AddSingleton(new NpgsqlSlimDataSourceBuilder("Host=127.0.0.1;Port=1;Database=unused;Username=postgres").Build());
        enabledServices.AddExternalAuthentication(mockSettings, enableEngineering: true);

        using ServiceProvider enabledProvider = enabledServices.BuildServiceProvider();
        using IServiceScope enabledScope = enabledProvider.CreateScope();
        IExternalAuthService enabledAuthService = enabledScope.ServiceProvider.GetRequiredService<IExternalAuthService>();

        IExternalAuthProvider? orcid = enabledAuthService.GetProvider(ExternalAuthProviders.Orcid);
        Assert.NotNull(orcid);
        Assert.True(orcid.SecondaryLinkOnly);
        Assert.Contains(enabledAuthService.GetAvailableProviders(), p => p.Name == ExternalAuthProviders.Orcid && p.SecondaryLinkOnly);
    }

    [Fact]
    public async Task CompleteExternalSignInAsync_OrcidRejectedWhenUnlinked_AndAllowedWhenLinked()
    {
        Dictionary<string, long> links = [];
        await using FakePostgresQueryServer server = CreateLookupServer(links);
        server.Start();
        await using NpgsqlDataSource dataSource = NpgsqlDataSource.Create(server.ConnectionString);

        DateTimeOffset now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        MutableTimeProvider timeProvider = new(now);
        MockExternalAuthProvider orcidProvider = new(ExternalAuthProviders.Orcid, secondaryLinkOnly: true);

        UserEntity linkedUser = new()
        {
            Id = 50L,
            Username = "researcher",
            Email = "res@uni.edu",
            IsActive = true,
            Status = UserStatuses.Active
        };

        Mock<IRepository> repoMock = new();
        repoMock.Setup(r => r.GetAsync<UserEntity>(50L, It.IsAny<CancellationToken>())).ReturnsAsync(linkedUser);
        repoMock
            .Setup(r => r.GetFirstOrDefaultAsync<UserMfaSettingsEntity, UserMfaSettingsFilter>(
                It.IsAny<UserMfaSettingsFilter>(),
                It.IsAny<SortOrder>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((UserMfaSettingsEntity?)null);

        AuthenticationToken expectedToken = new("jwe-orcid-ok", now.AddMinutes(30));
        Mock<IAuthenticationTokenService> tokenServiceMock = new();
        tokenServiceMock
            .Setup(t => t.GenerateAccessToken(50L, null, null, false))
            .Returns(expectedToken);

        ExternalAuthService service = new(
            [orcidProvider],
            repoMock.Object,
            new CurrentUserProvider(),
            tokenServiceMock.Object,
            Mock.Of<IActionTokenService>(),
            dataSource,
            timeProvider,
            new ExternalAuthSettings { UseMockProviders = true });

        ExternalUserIdentity identity = new(ExternalAuthProviders.Orcid, "0000-0002-1825-0097", null, false, "Dr. Researcher", null);

        // 1. Unlinked ORCID -> 403 secondary_link_only, no user created
        (int unlinkedStatus, ExternalAuthCallbackResult unlinkedResult) = await service.CompleteExternalSignInAsync(identity, orcidProvider);
        Assert.Equal(403, unlinkedStatus);
        Assert.Equal("secondary_link_only", unlinkedResult.Outcome);
        repoMock.Verify(r => r.InsertAsync(It.IsAny<UserEntity>(), It.IsAny<CancellationToken>()), Times.Never);

        // 2. Linked ORCID -> 200 authenticated
        links["orcid:0000-0002-1825-0097"] = 50L;
        (int linkedStatus, ExternalAuthCallbackResult linkedResult) = await service.CompleteExternalSignInAsync(identity, orcidProvider);
        Assert.Equal(200, linkedStatus);
        Assert.Equal("authenticated", linkedResult.Outcome);
        Assert.Equal(expectedToken, linkedResult.Token);
        Assert.All(server.RecordedQueries, q => Assert.Equal("SELECT public.find_user_id_by_external_login($1, $2)", q.Sql.Trim().TrimEnd(';')));
    }

    [Fact]
    public async Task CompleteExternalSignInAsync_NeverAutoMergesByEmail_IssuesLinkConfirmationToken()
    {
        await using FakePostgresQueryServer server = CreateLookupServer([]);
        server.Start();
        await using NpgsqlDataSource dataSource = NpgsqlDataSource.Create(server.ConnectionString);

        DateTimeOffset now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        MutableTimeProvider timeProvider = new(now);
        MockExternalAuthProvider googleProvider = new(ExternalAuthProviders.Google, secondaryLinkOnly: false);

        UserEntity existingUser = new()
        {
            Id = 88L,
            Username = "existing",
            Email = "alice@example.com",
            IsActive = true,
            Status = UserStatuses.Active
        };

        Mock<IRepository> repoMock = new();
        repoMock
            .Setup(r => r.GetFirstOrDefaultAsync<UserEntity, UserFilter>(
                It.Is<UserFilter>(f => f.Email == "alice@example.com"),
                It.IsAny<SortOrder>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingUser);

        Mock<IActionTokenService> actionTokenMock = new();
        actionTokenMock
            .Setup(a => a.IssueAsync(
                88L,
                ActionTokenPurposes.ExternalLinkConfirmation,
                null,
                It.Is<string>(m => m.Contains("google", StringComparison.Ordinal) && m.Contains("google-sub-123", StringComparison.Ordinal)),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new IssuedActionToken("pending-confirm-token", now.AddMinutes(30), ActionTokenPurposes.ExternalLinkConfirmation));

        Mock<IEmailService> emailServiceMock = new();
        emailServiceMock
            .Setup(e => e.SendAsync(
                "alice@example.com",
                It.IsAny<string>(),
                It.Is<string>(body => body.Contains("pending-confirm-token", StringComparison.Ordinal)),
                true))
            .ReturnsAsync(true);

        ExternalAuthService service = new(
            logger: null,
            [googleProvider],
            repoMock.Object,
            new CurrentUserProvider(),
            Mock.Of<IAuthenticationTokenService>(),
            actionTokenMock.Object,
            emailServiceMock.Object,
            dataSource,
            timeProvider,
            new ExternalAuthSettings { UseMockProviders = true });

        ExternalUserIdentity identity = new(ExternalAuthProviders.Google, "google-sub-123", "ALICE@EXAMPLE.COM", true, "Alice", null);

        (int statusCode, ExternalAuthCallbackResult result) = await service.CompleteExternalSignInAsync(identity, googleProvider);

        Assert.Equal(409, statusCode);
        Assert.Equal("external_link_confirmation_required", result.Outcome);
        Assert.Null(result.PendingLinkToken);
        Assert.Equal("alice@example.com", result.ProviderEmail);
        Assert.Null(result.Token);

        repoMock.Verify(r => r.InsertAsync(It.IsAny<UserEntity>(), It.IsAny<CancellationToken>()), Times.Never);
        repoMock.Verify(r => r.InsertAsync(It.IsAny<UserExternalLoginEntity>(), It.IsAny<CancellationToken>()), Times.Never);
        actionTokenMock.VerifyAll();
        emailServiceMock.VerifyAll();
    }

    [Fact]
    public async Task CompleteExternalSignInAsync_LinkedUserWithMfaEnabled_IssuesChallenge_AndInactiveUserReturns403()
    {
        Dictionary<string, long> links = new()
        {
            ["google:sub-mfa"] = 60L,
            ["google:sub-suspended"] = 61L
        };
        await using FakePostgresQueryServer server = CreateLookupServer(links);
        server.Start();
        await using NpgsqlDataSource dataSource = NpgsqlDataSource.Create(server.ConnectionString);

        DateTimeOffset now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        MutableTimeProvider timeProvider = new(now);
        MockExternalAuthProvider googleProvider = new(ExternalAuthProviders.Google, secondaryLinkOnly: false);

        Mock<IRepository> repoMock = new();
        repoMock.Setup(r => r.GetAsync<UserEntity>(60L, It.IsAny<CancellationToken>())).ReturnsAsync(new UserEntity
        {
            Id = 60L,
            Username = "mfa_user",
            IsActive = true,
            Status = UserStatuses.Active
        });
        repoMock.Setup(r => r.GetAsync<UserEntity>(61L, It.IsAny<CancellationToken>())).ReturnsAsync(new UserEntity
        {
            Id = 61L,
            Username = "suspended_user",
            IsActive = true,
            Status = UserStatuses.Suspended
        });
        repoMock
            .Setup(r => r.GetFirstOrDefaultAsync<UserMfaSettingsEntity, UserMfaSettingsFilter>(
                It.Is<UserMfaSettingsFilter>(f => f.UserId == 60L && f.IsEnabled == true),
                It.IsAny<SortOrder>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserMfaSettingsEntity
            {
                Id = 1L,
                UserId = 60L,
                IsEnabled = true,
                TotpSecretEncrypted = "enc",
                RecoveryCodesEncrypted = "enc"
            });

        AuthenticationToken challengeToken = new("jwe-mfa-challenge", now.AddMinutes(5), requiresMfa: true);
        Mock<IAuthenticationTokenService> tokenServiceMock = new();
        tokenServiceMock
            .Setup(t => t.GenerateMfaChallengeToken(60L, null, null))
            .Returns(challengeToken);

        ExternalAuthService service = new(
            [googleProvider],
            repoMock.Object,
            new CurrentUserProvider(),
            tokenServiceMock.Object,
            Mock.Of<IActionTokenService>(),
            dataSource,
            timeProvider,
            new ExternalAuthSettings { UseMockProviders = true });

        (int mfaStatus, ExternalAuthCallbackResult mfaResult) = await service.CompleteExternalSignInAsync(
            new ExternalUserIdentity(ExternalAuthProviders.Google, "sub-mfa", "mfa@example.com", true, "MFA User", null),
            googleProvider);
        Assert.Equal(200, mfaStatus);
        Assert.Equal("mfa_required", mfaResult.Outcome);
        Assert.Equal(challengeToken, mfaResult.Token);

        (int suspendedStatus, ExternalAuthCallbackResult suspendedResult) = await service.CompleteExternalSignInAsync(
            new ExternalUserIdentity(ExternalAuthProviders.Google, "sub-suspended", "sus@example.com", true, "Suspended", null),
            googleProvider);
        Assert.Equal(403, suspendedStatus);
        Assert.Equal("account_not_active", suspendedResult.Outcome);
    }
}
