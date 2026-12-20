namespace MelloSilveiraTools.Legal.Integrations.Infrastructure;

/// <summary>
/// Provides reversible authenticated encryption (AES-256-GCM) for tenant-level integration secrets
/// such as BYOK AI provider API keys and DataJud API keys.
/// </summary>
public interface ILegalSecretProtector
{
    /// <summary>
    /// Encrypts the supplied plaintext secret into a Base64-encoded AES-256-GCM envelope.
    /// </summary>
    /// <param name="plaintext">Secret plaintext to protect.</param>
    /// <returns>Base64-encoded ciphertext envelope containing nonce, authentication tag, and ciphertext.</returns>
    string Encrypt(string plaintext);

    /// <summary>
    /// Decrypts a Base64-encoded AES-256-GCM envelope produced by <see cref="Encrypt"/>.
    /// </summary>
    /// <param name="encryptedPayload">Base64-encoded ciphertext envelope.</param>
    /// <returns>Recovered plaintext secret.</returns>
    string Decrypt(string encryptedPayload);
}
