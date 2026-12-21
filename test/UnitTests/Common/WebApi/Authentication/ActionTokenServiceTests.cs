using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.WebApi.Authentication.Services;
using Moq;
using Npgsql;
using System.Security.Cryptography;
using System.Text;
using UnitTests.WebApi.Fixtures;

namespace UnitTests.WebApi.Authentication;

public sealed class ActionTokenServiceTests
{
    private sealed class MutableTimeProvider(DateTimeOffset initialUtcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = initialUtcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);
    }

    private static readonly FakePostgresQueryServer.ColumnDef[] TokenColumns =
    [
        new("id", 20, 8),
        new("creation_timestamp", 1184, 8),
        new("user_id", 20, 8),
        new("company_id", 20, 8),
        new("token_hash", 25, -1),
        new("purpose", 25, -1),
        new("metadata_json", 25, -1),
        new("expires_at", 1184, 8),
        new("consumed_at", 1184, 8)
    ];

    [Theory]
    [InlineData(ActionTokenPurposes.PasswordReset, 60)]
    [InlineData(ActionTokenPurposes.EmailVerification, 24 * 60)]
    [InlineData(ActionTokenPurposes.CompanyInvite, 7 * 24 * 60)]
    [InlineData(ActionTokenPurposes.ExternalLinkConfirmation, 30)]
    public async Task IssueAsync_PersistsOnlySha256HashAndSetsPurposeTtl(string purpose, int expectedMinutes)
    {
        DateTimeOffset now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        MutableTimeProvider timeProvider = new(now);

        UserActionTokenEntity? persisted = null;
        Mock<IRepository> repoMock = new();
        repoMock
            .Setup(r => r.InsertAsync(It.IsAny<UserActionTokenEntity>(), It.IsAny<CancellationToken>()))
            .Callback<UserActionTokenEntity, CancellationToken>((e, _) => persisted = e)
            .ReturnsAsync(1L);

        await using NpgsqlDataSource dataSource = new NpgsqlSlimDataSourceBuilder("Host=127.0.0.1;Port=1;Database=unused;Username=postgres").Build();
        ActionTokenService service = new(repoMock.Object, dataSource, timeProvider);

        IssuedActionToken issued = await service.IssueAsync(userId: 15L, purpose: purpose, companyId: 3L, metadataJson: "{\"k\":\"v\"}");

        Assert.NotNull(persisted);
        Assert.False(string.IsNullOrWhiteSpace(issued.PlaintextToken));
        Assert.Equal(purpose, issued.Purpose);
        Assert.Equal(now.AddMinutes(expectedMinutes), issued.ExpiresAt);
        Assert.Equal(now.AddMinutes(expectedMinutes), persisted.ExpiresAt);
        Assert.Null(persisted.ConsumedAt);
        Assert.Equal(15L, persisted.UserId);
        Assert.Equal(3L, persisted.CompanyId);
        Assert.Equal("{\"k\":\"v\"}", persisted.MetadataJson);

        string expectedHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(issued.PlaintextToken)));
        Assert.Equal(expectedHash, persisted.TokenHash);
        Assert.Equal(expectedHash, service.ComputeHash(issued.PlaintextToken));
        Assert.NotEqual(issued.PlaintextToken, persisted.TokenHash);
        Assert.Equal(64, persisted.TokenHash.Length);
    }

    [Fact]
    public async Task ConsumeAsync_EnforcesSingleUsePurposeMatchAndTtlExpiry()
    {
        DateTimeOffset now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        MutableTimeProvider timeProvider = new(now);

        List<UserActionTokenEntity> table = [];
        long nextId = 0L;

        Mock<IRepository> repoMock = new();
        repoMock
            .Setup(r => r.InsertAsync(It.IsAny<UserActionTokenEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((UserActionTokenEntity e, CancellationToken _) =>
            {
                long id = ++nextId;
                table.Add(e with { Id = id, CreationTimestamp = timeProvider.GetUtcNow() });
                return id;
            });

        await using FakePostgresQueryServer server = new((sql, parameters) =>
        {
            DateTimeOffset queryNow = FakePostgresQueryServer.DecodeTimestamptzParam(parameters[0]!);
            string hash = FakePostgresQueryServer.DecodeTextParam(parameters[1]!);
            string purpose = FakePostgresQueryServer.DecodeTextParam(parameters[2]!);

            int index = table.FindIndex(r =>
                string.Equals(r.TokenHash, hash, StringComparison.Ordinal)
                && string.Equals(r.Purpose, purpose, StringComparison.Ordinal)
                && r.ConsumedAt is null
                && r.ExpiresAt > queryNow);

            if (index < 0)
                return new FakePostgresQueryServer.QueryReply(TokenColumns, [], "UPDATE 0");

            UserActionTokenEntity updated = table[index] with { ConsumedAt = queryNow };
            table[index] = updated;
            return new FakePostgresQueryServer.QueryReply(
                TokenColumns,
                [[updated.Id, updated.CreationTimestamp, updated.UserId, updated.CompanyId, updated.TokenHash, updated.Purpose, updated.MetadataJson, updated.ExpiresAt, updated.ConsumedAt]],
                "UPDATE 1");
        });
        server.Start();

        await using NpgsqlDataSource dataSource = NpgsqlDataSource.Create(server.ConnectionString);
        ActionTokenService service = new(repoMock.Object, dataSource, timeProvider);

        // Blank token short-circuits without hitting DB
        Assert.Null(await service.ConsumeAsync("   ", ActionTokenPurposes.PasswordReset));
        Assert.Empty(server.RecordedQueries);

        // Issue two tokens (30-min external link confirmation tokens)
        IssuedActionToken singleUseToken = await service.IssueAsync(42L, ActionTokenPurposes.ExternalLinkConfirmation, companyId: null, "{\"p\":\"google\"}");
        IssuedActionToken expiringToken = await service.IssueAsync(42L, ActionTokenPurposes.ExternalLinkConfirmation);

        // Wrong purpose rejected
        Assert.Null(await service.ConsumeAsync(singleUseToken.PlaintextToken, ActionTokenPurposes.PasswordReset));

        // Plaintext token never appears in any bound SQL parameter
        Assert.DoesNotContain(
            server.RecordedQueries.SelectMany(q => q.Params).Where(p => p is not null),
            p => FakePostgresQueryServer.DecodeTextParam(p!).Contains(singleUseToken.PlaintextToken, StringComparison.Ordinal));

        // First consume succeeds
        UserActionTokenEntity? consumed = await service.ConsumeAsync(singleUseToken.PlaintextToken, ActionTokenPurposes.ExternalLinkConfirmation);
        Assert.NotNull(consumed);
        Assert.Equal(42L, consumed.UserId);
        Assert.Equal(now, consumed.ConsumedAt);
        Assert.Equal(service.ComputeHash(singleUseToken.PlaintextToken), consumed.TokenHash);

        // Second consume (replay) returns null (single-use)
        Assert.Null(await service.ConsumeAsync(singleUseToken.PlaintextToken, ActionTokenPurposes.ExternalLinkConfirmation));

        // Advance past 30-min TTL -> expiringToken rejected
        timeProvider.Advance(TimeSpan.FromMinutes(30));
        Assert.Null(await service.ConsumeAsync(expiringToken.PlaintextToken, ActionTokenPurposes.ExternalLinkConfirmation));

        Assert.All(server.RecordedQueries, q =>
        {
            Assert.Contains("UPDATE user_action_tokens", q.Sql, StringComparison.Ordinal);
            Assert.Contains("WHERE token_hash = $2", q.Sql, StringComparison.Ordinal);
            Assert.Contains("consumed_at IS NULL", q.Sql, StringComparison.Ordinal);
            Assert.Contains("expires_at > $1", q.Sql, StringComparison.Ordinal);
        });
    }
}
