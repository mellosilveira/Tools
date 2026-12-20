namespace MelloSilveiraTools.WebApi.Authentication.Services;

/// <summary>
/// Provides RFC 6238 TOTP generation, verification, recovery code management, and authenticated encryption
/// for persisting user MFA secrets in PostgreSQL.
/// </summary>
public interface ITotpService
{
    /// <summary>
    /// Generates a new random RFC 4648 Base32-encoded 160-bit TOTP shared secret.
    /// </summary>
    /// <returns>Base32-encoded secret without padding.</returns>
    string GenerateSecret();

    /// <summary>
    /// Builds an <c>otpauth://totp</c> provisioning URI compatible with standard authenticator apps.
    /// </summary>
    /// <param name="accountName">Account label (e.g., username or email).</param>
    /// <param name="base32Secret">Base32-encoded shared secret.</param>
    /// <returns>The provisioning URI string.</returns>
    string BuildOtpAuthUri(string accountName, string base32Secret);

    /// <summary>
    /// Verifies a 6-digit TOTP code against <paramref name="base32Secret"/> allowing ±1 time step (30s period).
    /// </summary>
    /// <param name="base32Secret">Base32-encoded shared secret.</param>
    /// <param name="code">Candidate 6-digit code supplied by the user.</param>
    /// <returns><see langword="true"/> when the code matches the current, previous, or next window.</returns>
    bool VerifyCode(string base32Secret, string code);

    /// <summary>
    /// Generates 8 cryptographically random single-use recovery codes.
    /// </summary>
    /// <returns>Array of plaintext recovery codes to display once to the user.</returns>
    string[] GenerateRecoveryCodes();

    /// <summary>
    /// Encrypts a plaintext payload (secret or serialized recovery codes) using AES-256-GCM.
    /// </summary>
    /// <param name="plaintext">Plaintext string to encrypt.</param>
    /// <returns>Base64-encoded ciphertext envelope containing nonce, authentication tag, and ciphertext.</returns>
    string Encrypt(string plaintext);

    /// <summary>
    /// Decrypts a Base64-encoded AES-256-GCM envelope produced by <see cref="Encrypt"/>.
    /// </summary>
    /// <param name="encryptedPayload">Base64-encoded envelope.</param>
    /// <returns>The decrypted plaintext string.</returns>
    string Decrypt(string encryptedPayload);

    /// <summary>
    /// Hashes and encrypts a collection of plaintext recovery codes for database storage.
    /// </summary>
    /// <param name="plaintextCodes">Plaintext recovery codes.</param>
    /// <returns>Encrypted JSON array of normalized SHA-256 hashes.</returns>
    string EncryptRecoveryCodes(IReadOnlyCollection<string> plaintextCodes);

    /// <summary>
    /// Attempts to validate and consume a single-use recovery code from <paramref name="encryptedRecoveryCodes"/>.
    /// </summary>
    /// <param name="encryptedRecoveryCodes">Encrypted JSON array of remaining SHA-256 code hashes.</param>
    /// <param name="candidateCode">Recovery code provided by the user.</param>
    /// <param name="updatedEncryptedRecoveryCodes">Updated encrypted payload with the consumed code removed when valid.</param>
    /// <returns><see langword="true"/> when the recovery code matched and was consumed; otherwise <see langword="false"/>.</returns>
    bool TryConsumeRecoveryCode(string encryptedRecoveryCodes, string candidateCode, out string updatedEncryptedRecoveryCodes);
}
