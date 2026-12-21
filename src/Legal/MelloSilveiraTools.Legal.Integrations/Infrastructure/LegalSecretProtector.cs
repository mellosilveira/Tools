using System.Security.Cryptography;
using System.Text;

namespace MelloSilveiraTools.Legal.Integrations.Infrastructure;

/// <summary>
/// Thread-safe, Native AOT-compatible AES-256-GCM secret protector deriving its 256-bit key via HKDF-SHA256.
/// Mirrors the envelope layout used by <c>TotpService</c> (<c>[nonce:12][tag:16][ciphertext:*]</c>).
/// </summary>
public sealed class LegalSecretProtector : ILegalSecretProtector
{
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly byte[]? _encryptionKey;

    /// <summary>
    /// Initializes a new instance of <see cref="LegalSecretProtector"/>.
    /// </summary>
    /// <param name="masterKey">
    /// Optional master key material used to derive the AES-256-GCM key via HKDF-SHA256.
    /// When <see langword="null"/> or whitespace, cryptographic calls throw <see cref="InvalidOperationException"/>.
    /// </param>
    public LegalSecretProtector(string? masterKey)
    {
        _encryptionKey = string.IsNullOrWhiteSpace(masterKey) ? null : DeriveEncryptionKey(masterKey);
    }

    /// <inheritdoc/>
    public string Encrypt(string plaintext)
    {
        byte[] key = RequireKey();
        byte[] plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
        byte[] nonce = RandomNumberGenerator.GetBytes(NonceSize);
        byte[] ciphertext = new byte[plaintextBytes.Length];
        byte[] tag = new byte[TagSize];

        using AesGcm aes = new(key, TagSize);
        aes.Encrypt(nonce, plaintextBytes, ciphertext, tag);

        byte[] envelope = new byte[NonceSize + TagSize + ciphertext.Length];
        Buffer.BlockCopy(nonce, 0, envelope, 0, NonceSize);
        Buffer.BlockCopy(tag, 0, envelope, NonceSize, TagSize);
        Buffer.BlockCopy(ciphertext, 0, envelope, NonceSize + TagSize, ciphertext.Length);
        return Convert.ToBase64String(envelope);
    }

    /// <inheritdoc/>
    public string Decrypt(string encryptedPayload)
    {
        byte[] key = RequireKey();
        byte[] envelope = Convert.FromBase64String(encryptedPayload);
        if (envelope.Length < NonceSize + TagSize)
            throw new CryptographicException("Invalid encrypted legal secret payload.");

        byte[] nonce = envelope[..NonceSize];
        byte[] tag = envelope[NonceSize..(NonceSize + TagSize)];
        byte[] ciphertext = envelope[(NonceSize + TagSize)..];
        byte[] plaintextBytes = new byte[ciphertext.Length];

        using AesGcm aes = new(key, TagSize);
        aes.Decrypt(nonce, ciphertext, tag, plaintextBytes);
        return Encoding.UTF8.GetString(plaintextBytes);
    }

    private byte[] RequireKey()
        => _encryptionKey ?? throw new InvalidOperationException(
            "No encryption key is configured for ILegalSecretProtector. Set LegalIntegrationsSettings.EncryptionKey or register JwtSettings.");

    private static byte[] DeriveEncryptionKey(string masterKey)
    {
        byte[] ikm = Encoding.UTF8.GetBytes(masterKey);
        byte[] salt = Encoding.UTF8.GetBytes("MelloSilveiraTools:LegalSecretsSalt:v1");
        byte[] info = Encoding.UTF8.GetBytes("MelloSilveiraTools:LegalSecretsAes256Gcm:v1");
        return HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, outputLength: 32, salt: salt, info: info);
    }
}
