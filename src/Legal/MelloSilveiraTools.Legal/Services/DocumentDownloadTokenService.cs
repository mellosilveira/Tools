using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace MelloSilveiraTools.Legal.Services;

/// <summary>
/// Parsed scope contained in a validated signed document download token.
/// </summary>
/// <param name="CompanyId">Tenant company identifier.</param>
/// <param name="DocumentId">Target vaulted document identifier.</param>
/// <param name="UserId">User identifier authorized to download the document.</param>
/// <param name="ExpiresAtUtc">UTC expiration timestamp of the token.</param>
public readonly record struct DocumentDownloadTokenPayload(
    long CompanyId,
    long DocumentId,
    long UserId,
    DateTimeOffset ExpiresAtUtc);

/// <summary>
/// Generates and validates short-lived HMAC-SHA256 signed download tokens scoped to
/// <c>(company_id, document_id, user_id, expires_at)</c>.
/// </summary>
public interface IDocumentDownloadTokenService
{
    /// <summary>
    /// Creates a signed download token valid for the configured TTL.
    /// </summary>
    /// <param name="companyId">Owning company identifier.</param>
    /// <param name="documentId">Target document identifier.</param>
    /// <param name="userId">Requesting user identifier.</param>
    /// <returns>The signed URL-safe token and its UTC expiration timestamp.</returns>
    (string Token, DateTimeOffset ExpiresAtUtc) CreateToken(long companyId, long documentId, long userId);

    /// <summary>
    /// Validates the signature and expiration of <paramref name="token"/> and returns its scoped payload.
    /// </summary>
    /// <param name="token">Signed token string.</param>
    /// <param name="payload">Extracted payload when valid.</param>
    /// <returns><see langword="true"/> when the signature matches and the token has not expired; otherwise <see langword="false"/>.</returns>
    bool TryValidateToken(string? token, out DocumentDownloadTokenPayload payload);
}

/// <summary>
/// Thread-safe HMAC-SHA256 implementation of <see cref="IDocumentDownloadTokenService"/>.
/// </summary>
/// <param name="timeProvider">Mandatory clock abstraction used for issuance and expiration checks.</param>
/// <param name="signingKey">Secret HMAC-SHA256 signing key (falls back to derived machine-independent error if missing).</param>
/// <param name="tokenTtlSeconds">Optional token lifetime in seconds; defaults to 300 seconds when omitted.</param>
public sealed class DocumentDownloadTokenService(
    TimeProvider timeProvider,
    string signingKey,
    int? tokenTtlSeconds = null) : IDocumentDownloadTokenService
{
    private const int DefaultTtlSeconds = 300;
    private const char Separator = '.';

    private readonly byte[] _keyBytes = SHA256.HashData(
        Encoding.UTF8.GetBytes($"MelloSilveiraTools.Legal.DocumentDownload:{signingKey}"));

    private readonly int _ttlSeconds = tokenTtlSeconds is > 0 ? tokenTtlSeconds.Value : DefaultTtlSeconds;

    /// <inheritdoc/>
    public (string Token, DateTimeOffset ExpiresAtUtc) CreateToken(long companyId, long documentId, long userId)
    {
        DateTimeOffset expiresAtUtc = timeProvider.GetUtcNow().AddSeconds(_ttlSeconds);
        long expiresUnix = expiresAtUtc.ToUnixTimeSeconds();
        string rawPayload = string.Create(
            CultureInfo.InvariantCulture,
            $"{companyId}{Separator}{documentId}{Separator}{userId}{Separator}{expiresUnix}");
        byte[] payloadBytes = Encoding.UTF8.GetBytes(rawPayload);
        byte[] signatureBytes = HMACSHA256.HashData(_keyBytes, payloadBytes);

        string token = $"{Base64UrlEncode(payloadBytes)}{Separator}{Base64UrlEncode(signatureBytes)}";
        return (token, expiresAtUtc);
    }

    /// <inheritdoc/>
    public bool TryValidateToken(string? token, out DocumentDownloadTokenPayload payload)
    {
        payload = default;
        if (string.IsNullOrWhiteSpace(token))
            return false;

        int dotIndex = token.IndexOf(Separator);
        if (dotIndex <= 0 || dotIndex >= token.Length - 1)
            return false;

        string encodedPayload = token[..dotIndex];
        string encodedSignature = token[(dotIndex + 1)..];
        if (encodedSignature.Contains(Separator, StringComparison.Ordinal))
            return false;

        if (!TryBase64UrlDecode(encodedPayload, out byte[] payloadBytes)
            || !TryBase64UrlDecode(encodedSignature, out byte[] providedSignature))
        {
            return false;
        }

        byte[] expectedSignature = HMACSHA256.HashData(_keyBytes, payloadBytes);
        bool signatureMatches = CryptographicOperations.FixedTimeEquals(expectedSignature, providedSignature);
        if (!signatureMatches)
            return false;

        string rawPayload = Encoding.UTF8.GetString(payloadBytes);
        string[] parts = rawPayload.Split(Separator);
        if (parts.Length != 4)
            return false;

        bool parsedCompany = long.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out long companyId);
        bool parsedDocument = long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long documentId);
        bool parsedUser = long.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out long userId);
        bool parsedExpiry = long.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out long expiresUnix);

        if (!parsedCompany || !parsedDocument || !parsedUser || !parsedExpiry)
            return false;

        if (companyId <= 0 || documentId <= 0 || userId <= 0)
            return false;

        DateTimeOffset expiresAtUtc = DateTimeOffset.FromUnixTimeSeconds(expiresUnix);
        DateTimeOffset now = timeProvider.GetUtcNow();
        if (expiresAtUtc <= now)
            return false;

        payload = new DocumentDownloadTokenPayload(companyId, documentId, userId, expiresAtUtc);
        return true;
    }

    private static string Base64UrlEncode(byte[] bytes)
        => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static bool TryBase64UrlDecode(string input, out byte[] result)
    {
        string normalized = input.Replace('-', '+').Replace('_', '/');
        int padding = normalized.Length % 4;
        if (padding == 2)
            normalized += "==";
        else if (padding == 3)
            normalized += "=";
        else if (padding == 1)
        {
            result = [];
            return false;
        }

        try
        {
            result = Convert.FromBase64String(normalized);
            return true;
        }
        catch (FormatException)
        {
            result = [];
            return false;
        }
    }
}
