using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.Repositories;
using Npgsql;
using System.Security.Cryptography;
using System.Text;

namespace MelloSilveiraTools.WebApi.Authentication.Services;

/// <summary>
/// Issues and atomically consumes single-use, SHA-256-hashed action tokens in <c>user_action_tokens</c>.
/// </summary>
/// <param name="repository">Repository used to persist newly issued hashed tokens.</param>
/// <param name="dataSource">PostgreSQL data source used for atomic conditional token consumption.</param>
/// <param name="timeProvider">Mandatory time provider used for expiration timestamps and consumption checks.</param>
public sealed class ActionTokenService(
    IRepository repository,
    NpgsqlDataSource dataSource,
    TimeProvider timeProvider) : IActionTokenService
{
    private const int TokenByteLength = 32;

    /// <inheritdoc/>
    public async Task<IssuedActionToken> IssueAsync(
        long userId,
        string purpose,
        long? companyId = null,
        string? metadataJson = null,
        CancellationToken cancellationToken = default)
    {
        byte[] randomBytes = RandomNumberGenerator.GetBytes(TokenByteLength);
        string plaintextToken = ToBase64Url(randomBytes);
        string tokenHash = ComputeHash(plaintextToken);

        DateTimeOffset utcNow = timeProvider.GetUtcNow();
        DateTimeOffset expiresAt = utcNow.Add(GetLifetime(purpose));

        UserActionTokenEntity entity = new()
        {
            UserId = userId,
            CompanyId = companyId,
            TokenHash = tokenHash,
            Purpose = purpose,
            MetadataJson = metadataJson,
            ExpiresAt = expiresAt,
            ConsumedAt = null
        };

        await repository.InsertAsync(entity, cancellationToken).ConfigureAwait(false);
        return new IssuedActionToken(plaintextToken, expiresAt, purpose);
    }

    /// <inheritdoc/>
    public async Task<UserActionTokenEntity?> ConsumeAsync(
        string plaintextToken,
        string purpose,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(plaintextToken))
            return null;

        string tokenHash = ComputeHash(plaintextToken.Trim());
        DateTimeOffset utcNow = timeProvider.GetUtcNow();

        const string sql = """
            UPDATE user_action_tokens
            SET consumed_at = @Now
            WHERE token_hash = @TokenHash
              AND purpose = @Purpose
              AND consumed_at IS NULL
              AND expires_at > @Now
            RETURNING id, creation_timestamp, user_id, company_id, token_hash, purpose, metadata_json, expires_at, consumed_at;
            """;

        await using NpgsqlConnection connection = await dataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlCommand command = new(sql, connection);
        command.Parameters.AddWithValue("Now", utcNow);
        command.Parameters.AddWithValue("TokenHash", tokenHash);
        command.Parameters.AddWithValue("Purpose", purpose);

        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            return null;

        return new UserActionTokenEntity
        {
            Id = reader.GetInt64(0),
            CreationTimestamp = reader.GetFieldValue<DateTimeOffset>(1),
            UserId = reader.GetInt64(2),
            CompanyId = reader.IsDBNull(3) ? null : reader.GetInt64(3),
            TokenHash = reader.GetString(4),
            Purpose = reader.GetString(5),
            MetadataJson = reader.IsDBNull(6) ? null : reader.GetString(6),
            ExpiresAt = reader.GetFieldValue<DateTimeOffset>(7),
            ConsumedAt = reader.IsDBNull(8) ? null : reader.GetFieldValue<DateTimeOffset>(8)
        };
    }

    /// <inheritdoc/>
    public string ComputeHash(string plaintextToken)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(plaintextToken);
        byte[] hash = SHA256.HashData(bytes);
        return Convert.ToHexStringLower(hash);
    }

    private static TimeSpan GetLifetime(string purpose) => purpose switch
    {
        ActionTokenPurposes.PasswordReset => TimeSpan.FromHours(1),
        ActionTokenPurposes.EmailVerification => TimeSpan.FromHours(24),
        ActionTokenPurposes.CompanyInvite => TimeSpan.FromDays(7),
        ActionTokenPurposes.ExternalLinkConfirmation => TimeSpan.FromMinutes(30),
        _ => TimeSpan.FromHours(1)
    };

    private static string ToBase64Url(byte[] bytes)
        => Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
}
