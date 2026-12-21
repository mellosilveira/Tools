using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;

namespace MelloSilveiraTools.WebApi.Authentication.Services;

/// <summary>
/// Represents a newly minted single-use action token whose plaintext value is returned once to the caller
/// while only its SHA-256 hash is persisted in PostgreSQL.
/// </summary>
/// <param name="PlaintextToken">URL-safe random token to transmit to the user (never persisted).</param>
/// <param name="ExpiresAt">UTC expiration timestamp of the token.</param>
/// <param name="Purpose">Canonical token purpose from <c>ActionTokenPurposes</c>.</param>
public sealed record IssuedActionToken(string PlaintextToken, DateTimeOffset ExpiresAt, string Purpose);

/// <summary>
/// Manages single-use, SHA-256-hashed action tokens for password resets, email verification,
/// company invitations, and external identity link confirmations.
/// </summary>
public interface IActionTokenService
{
    /// <summary>
    /// Creates and persists a hashed action token with the standard TTL for <paramref name="purpose"/>.
    /// </summary>
    /// <param name="userId">Target user identifier.</param>
    /// <param name="purpose">Token purpose matching <c>ActionTokenPurposes</c>.</param>
    /// <param name="companyId">Optional associated company tenant identifier.</param>
    /// <param name="metadataJson">Optional JSON metadata bound to the token.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The issued token details including the one-time plaintext value.</returns>
    Task<IssuedActionToken> IssueAsync(
        long userId,
        string purpose,
        long? companyId = null,
        string? metadataJson = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically validates and consumes a single-use action token when unexpired, unconsumed, and matching <paramref name="purpose"/>.
    /// </summary>
    /// <param name="plaintextToken">URL-safe token supplied by the caller.</param>
    /// <param name="purpose">Expected token purpose.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The consumed <see cref="UserActionTokenEntity"/> when valid; otherwise <see langword="null"/>.</returns>
    Task<UserActionTokenEntity?> ConsumeAsync(
        string plaintextToken,
        string purpose,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Computes the lowercase hexadecimal SHA-256 hash of a plaintext action token.
    /// </summary>
    /// <param name="plaintextToken">Plaintext token string.</param>
    /// <returns>64-character lowercase hexadecimal SHA-256 hash.</returns>
    string ComputeHash(string plaintextToken);
}
