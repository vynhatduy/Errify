using System.Security.Cryptography;
using System.Text;
using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Infrastructure.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Errify.AIIntegration.Infrastructure.Security;

public sealed class AesGcmAiSecretProtector : IAiSecretProtector
{
    private const int NonceSizeBytes = 12;
    private const int TagSizeBytes = 16;
    private const string LegacyVersionPrefix = "v1:";
    private const string VersionPrefix = "v2:";
    private const string DevFallbackMaterial = "errify-local-development-ai-key-material-not-for-prod";
    private static readonly byte[] HkdfInfo = Encoding.UTF8.GetBytes("errify:ai-secret-protector:v2");

    private readonly byte[] _key;
    private readonly byte[] _legacyKey;

    public AesGcmAiSecretProtector(
        IOptions<AiIntegrationOptions> aiOptions,
        IConfiguration? configuration = null)
    {
        ArgumentNullException.ThrowIfNull(aiOptions);

        string material = aiOptions.Value.EncryptionKey;
        if (string.IsNullOrWhiteSpace(material))
        {
            material = configuration?["Jwt:SigningKey"] ?? string.Empty;
        }

        if (string.IsNullOrWhiteSpace(material))
        {
            material = DevFallbackMaterial;
        }

        byte[] ikm = Encoding.UTF8.GetBytes(material);
        _key = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, outputLength: 32, salt: null, info: HkdfInfo);
        _legacyKey = SHA256.HashData(ikm);
    }

    public string Encrypt(string plaintext)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plaintext);

        byte[] plainBytes = Encoding.UTF8.GetBytes(plaintext.Trim());
        byte[] nonce = new byte[NonceSizeBytes];
        RandomNumberGenerator.Fill(nonce);

        byte[] cipherBytes = new byte[plainBytes.Length];
        byte[] tag = new byte[TagSizeBytes];

        using var aes = new AesGcm(_key, TagSizeBytes);
        aes.Encrypt(nonce, plainBytes, cipherBytes, tag);

        byte[] combined = new byte[NonceSizeBytes + TagSizeBytes + cipherBytes.Length];
        Buffer.BlockCopy(nonce, 0, combined, 0, NonceSizeBytes);
        Buffer.BlockCopy(tag, 0, combined, NonceSizeBytes, TagSizeBytes);
        Buffer.BlockCopy(cipherBytes, 0, combined, NonceSizeBytes + TagSizeBytes, cipherBytes.Length);

        return VersionPrefix + Convert.ToBase64String(combined);
    }

    public string? Decrypt(string? ciphertext)
    {
        if (string.IsNullOrWhiteSpace(ciphertext))
        {
            return null;
        }

        string payload = ciphertext.Trim();
        byte[] activeKey;
        string encoded;
        if (payload.StartsWith(VersionPrefix, StringComparison.Ordinal))
        {
            activeKey = _key;
            encoded = payload[VersionPrefix.Length..];
        }
        else if (payload.StartsWith(LegacyVersionPrefix, StringComparison.Ordinal))
        {
            activeKey = _legacyKey;
            encoded = payload[LegacyVersionPrefix.Length..];
        }
        else
        {
            return null;
        }

        try
        {
            byte[] combined = Convert.FromBase64String(encoded);
            if (combined.Length < NonceSizeBytes + TagSizeBytes)
            {
                return null;
            }

            ReadOnlySpan<byte> span = combined;
            ReadOnlySpan<byte> nonce = span[..NonceSizeBytes];
            ReadOnlySpan<byte> tag = span.Slice(NonceSizeBytes, TagSizeBytes);
            ReadOnlySpan<byte> cipherBytes = span[(NonceSizeBytes + TagSizeBytes)..];

            byte[] plainBytes = new byte[cipherBytes.Length];
            using var aes = new AesGcm(activeKey, TagSizeBytes);
            aes.Decrypt(nonce, cipherBytes, tag, plainBytes);

            return Encoding.UTF8.GetString(plainBytes);
        }
        catch (FormatException)
        {
            return null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    public string CreateHint(string rawKey)
    {
        if (string.IsNullOrWhiteSpace(rawKey))
        {
            return string.Empty;
        }

        string trimmed = rawKey.Trim();
        return trimmed.Length <= 4 ? new string('*', trimmed.Length) : trimmed[^4..];
    }

    public string? Mask(string? hintOrRaw)
    {
        if (string.IsNullOrWhiteSpace(hintOrRaw))
        {
            return null;
        }

        string trimmed = hintOrRaw.Trim();
        string suffix = trimmed.Length <= 4 ? trimmed : trimmed[^4..];
        return $"••••••••{suffix}";
    }
}
