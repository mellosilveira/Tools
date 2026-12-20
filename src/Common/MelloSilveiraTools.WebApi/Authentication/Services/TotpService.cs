using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MelloSilveiraTools.WebApi.Authentication.Services;

/// <summary>
/// Pure .NET RFC 6238 TOTP and AES-256-GCM secret-protection service backed strictly by <see cref="TimeProvider"/>.
/// </summary>
/// <param name="timeProvider">Mandatory time provider used to evaluate TOTP 30-second steps.</param>
/// <param name="jwtSettings">JWT settings supplying the master key material for HKDF-derived AES-256-GCM encryption.</param>
public sealed class TotpService(TimeProvider timeProvider, JwtSettings jwtSettings) : ITotpService
{
    private const int SecretByteLength = 20;
    private const int Digits = 6;
    private const int PeriodSeconds = 30;
    private const int WindowTolerance = 1;
    private const int RecoveryCodeCount = 8;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const string RecoveryAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private readonly byte[] _encryptionKey = DeriveEncryptionKey(jwtSettings.EncryptionKey);

    /// <inheritdoc/>
    public string GenerateSecret()
    {
        byte[] secretBytes = RandomNumberGenerator.GetBytes(SecretByteLength);
        return Base32Encode(secretBytes);
    }

    /// <inheritdoc/>
    public string BuildOtpAuthUri(string accountName, string base32Secret)
    {
        string escapedIssuer = Uri.EscapeDataString(jwtSettings.Issuer);
        string escapedAccount = Uri.EscapeDataString(accountName);
        return $"otpauth://totp/{escapedIssuer}:{escapedAccount}?secret={base32Secret}&issuer={escapedIssuer}&algorithm=SHA1&digits={Digits}&period={PeriodSeconds}";
    }

    /// <inheritdoc/>
    public bool VerifyCode(string base32Secret, string code)
    {
        string normalizedCode = code.Replace(" ", string.Empty, StringComparison.Ordinal).Trim();
        if (normalizedCode.Length != Digits || !normalizedCode.All(char.IsAsciiDigit))
            return false;

        byte[] secretBytes = Base32Decode(base32Secret);
        if (secretBytes.Length == 0)
            return false;

        DateTimeOffset utcNow = timeProvider.GetUtcNow();
        long currentStep = utcNow.ToUnixTimeSeconds() / PeriodSeconds;
        byte[] candidateBytes = Encoding.ASCII.GetBytes(normalizedCode);

        bool matched = false;
        for (int offset = -WindowTolerance; offset <= WindowTolerance; offset++)
        {
            string expectedCode = ComputeTotpCode(secretBytes, currentStep + offset);
            byte[] expectedBytes = Encoding.ASCII.GetBytes(expectedCode);
            if (CryptographicOperations.FixedTimeEquals(candidateBytes, expectedBytes))
                matched = true;
        }

        return matched;
    }

    /// <inheritdoc/>
    public string[] GenerateRecoveryCodes()
    {
        string[] codes = new string[RecoveryCodeCount];
        for (int i = 0; i < RecoveryCodeCount; i++)
        {
            string part1 = GenerateRandomString(RecoveryAlphabet, 4);
            string part2 = GenerateRandomString(RecoveryAlphabet, 4);
            codes[i] = $"{part1}-{part2}";
        }

        return codes;
    }

    /// <inheritdoc/>
    public string Encrypt(string plaintext)
    {
        byte[] plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
        byte[] nonce = RandomNumberGenerator.GetBytes(NonceSize);
        byte[] ciphertext = new byte[plaintextBytes.Length];
        byte[] tag = new byte[TagSize];

        using AesGcm aes = new(_encryptionKey, TagSize);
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
        byte[] envelope = Convert.FromBase64String(encryptedPayload);
        if (envelope.Length < NonceSize + TagSize)
            throw new CryptographicException("Invalid encrypted MFA payload.");

        byte[] nonce = envelope[..NonceSize];
        byte[] tag = envelope[NonceSize..(NonceSize + TagSize)];
        byte[] ciphertext = envelope[(NonceSize + TagSize)..];
        byte[] plaintextBytes = new byte[ciphertext.Length];

        using AesGcm aes = new(_encryptionKey, TagSize);
        aes.Decrypt(nonce, ciphertext, tag, plaintextBytes);
        return Encoding.UTF8.GetString(plaintextBytes);
    }

    /// <inheritdoc/>
    public string EncryptRecoveryCodes(IReadOnlyCollection<string> plaintextCodes)
    {
        List<string> hashes = new(plaintextCodes.Count);
        foreach (string code in plaintextCodes)
        {
            hashes.Add(HashRecoveryCode(code));
        }

        string json = JsonSerializer.Serialize(hashes);
        return Encrypt(json);
    }

    /// <inheritdoc/>
    public bool TryConsumeRecoveryCode(string encryptedRecoveryCodes, string candidateCode, out string updatedEncryptedRecoveryCodes)
    {
        updatedEncryptedRecoveryCodes = encryptedRecoveryCodes;
        string candidateHash = HashRecoveryCode(candidateCode);
        if (string.IsNullOrEmpty(candidateHash))
            return false;

        string json = Decrypt(encryptedRecoveryCodes);
        List<string>? storedHashes = JsonSerializer.Deserialize<List<string>>(json);
        if (storedHashes is null || storedHashes.Count == 0)
            return false;

        byte[] candidateBytes = Encoding.ASCII.GetBytes(candidateHash);
        int matchedIndex = -1;
        for (int i = 0; i < storedHashes.Count; i++)
        {
            byte[] storedBytes = Encoding.ASCII.GetBytes(storedHashes[i]);
            if (storedBytes.Length == candidateBytes.Length && CryptographicOperations.FixedTimeEquals(candidateBytes, storedBytes))
                matchedIndex = i;
        }

        if (matchedIndex < 0)
            return false;

        storedHashes.RemoveAt(matchedIndex);
        string updatedJson = JsonSerializer.Serialize(storedHashes);
        updatedEncryptedRecoveryCodes = Encrypt(updatedJson);
        return true;
    }

    private static string ComputeTotpCode(byte[] secretBytes, long counter)
    {
        Span<byte> counterBytes = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counterBytes, counter);

        Span<byte> hash = stackalloc byte[20];
        HMACSHA1.HashData(secretBytes, counterBytes, hash);

        int offset = hash[hash.Length - 1] & 0x0F;
        int binaryCode =
            ((hash[offset] & 0x7F) << 24)
            | ((hash[offset + 1] & 0xFF) << 16)
            | ((hash[offset + 2] & 0xFF) << 8)
            | (hash[offset + 3] & 0xFF);

        int otp = binaryCode % 1_000_000;
        return otp.ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string HashRecoveryCode(string code)
    {
        string normalized = code.Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .Trim()
            .ToUpperInvariant();

        if (string.IsNullOrEmpty(normalized))
            return string.Empty;

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexStringLower(hash);
    }

    private static string GenerateRandomString(string alphabet, int length)
    {
        char[] chars = new char[length];
        for (int i = 0; i < length; i++)
        {
            int index = RandomNumberGenerator.GetInt32(alphabet.Length);
            chars[i] = alphabet[index];
        }

        return new string(chars);
    }

    private static byte[] DeriveEncryptionKey(string masterKey)
    {
        byte[] ikm = Encoding.UTF8.GetBytes(masterKey);
        byte[] salt = Encoding.UTF8.GetBytes("MelloSilveiraTools:TotpSalt:v1");
        byte[] info = Encoding.UTF8.GetBytes("MelloSilveiraTools:TotpAes256Gcm:v1");
        return HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, outputLength: 32, salt: salt, info: info);
    }

    /// <summary>
    /// Encodes bytes using RFC 4648 Base32 without padding characters.
    /// </summary>
    private static string Base32Encode(byte[] data)
    {
        if (data.Length == 0)
            return string.Empty;

        StringBuilder result = new((data.Length * 8 + 4) / 5);
        int buffer = data[0];
        int next = 1;
        int bitsLeft = 8;

        while (bitsLeft > 0 || next < data.Length)
        {
            if (bitsLeft < 5)
            {
                if (next < data.Length)
                {
                    buffer <<= 8;
                    buffer |= data[next++] & 0xFF;
                    bitsLeft += 8;
                }
                else
                {
                    int pad = 5 - bitsLeft;
                    buffer <<= pad;
                    bitsLeft += pad;
                }
            }

            int index = 0x1F & (buffer >> (bitsLeft - 5));
            bitsLeft -= 5;
            result.Append(Base32Alphabet[index]);
        }

        return result.ToString();
    }

    /// <summary>
    /// Decodes an RFC 4648 Base32 string (ignoring padding and whitespace).
    /// </summary>
    private static byte[] Base32Decode(string encoded)
    {
        string cleaned = encoded.Trim().TrimEnd('=').Replace(" ", string.Empty, StringComparison.Ordinal).ToUpperInvariant();
        if (cleaned.Length == 0)
            return [];

        List<byte> output = new(cleaned.Length * 5 / 8);
        int buffer = 0;
        int bitsLeft = 0;

        foreach (char c in cleaned)
        {
            int val = Base32Alphabet.IndexOf(c);
            if (val < 0)
                return [];

            buffer = (buffer << 5) | val;
            bitsLeft += 5;

            if (bitsLeft >= 8)
            {
                output.Add((byte)((buffer >> (bitsLeft - 8)) & 0xFF));
                bitsLeft -= 8;
            }
        }

        return [.. output];
    }
}
