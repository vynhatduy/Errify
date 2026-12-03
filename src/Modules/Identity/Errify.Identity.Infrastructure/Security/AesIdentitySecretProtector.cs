using System.Security.Cryptography;
using System.Text;
using Errify.Identity.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace Errify.Identity.Infrastructure.Security;

internal sealed class AesIdentitySecretProtector : IIdentitySecretProtector
{
    private const string Prefix = "enc1:";
    private readonly byte[] _key;

    public AesIdentitySecretProtector(IOptions<JwtOptions> jwtOptions)
    {
        string seed = string.IsNullOrWhiteSpace(jwtOptions.Value.SigningKey)
            ? "errify-dev-identity-secret-fallback-key"
            : jwtOptions.Value.SigningKey;
        _key = SHA256.HashData(Encoding.UTF8.GetBytes($"identity-smtp:{seed}"));
    }

    public string Protect(string plaintext)
    {
        if (string.IsNullOrEmpty(plaintext))
        {
            return string.Empty;
        }

        byte[] nonce = RandomNumberGenerator.GetBytes(12);
        byte[] plainBytes = Encoding.UTF8.GetBytes(plaintext);
        byte[] cipherBytes = new byte[plainBytes.Length];
        byte[] tag = new byte[16];

        using var aes = new AesGcm(_key, 16);
        aes.Encrypt(nonce, plainBytes, cipherBytes, tag);

        byte[] payload = new byte[nonce.Length + tag.Length + cipherBytes.Length];
        Buffer.BlockCopy(nonce, 0, payload, 0, nonce.Length);
        Buffer.BlockCopy(tag, 0, payload, nonce.Length, tag.Length);
        Buffer.BlockCopy(cipherBytes, 0, payload, nonce.Length + tag.Length, cipherBytes.Length);

        return Prefix + Convert.ToBase64String(payload);
    }

    public string Unprotect(string protectedText)
    {
        if (string.IsNullOrWhiteSpace(protectedText))
        {
            return string.Empty;
        }

        if (!protectedText.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return protectedText;
        }

        try
        {
            byte[] payload = Convert.FromBase64String(protectedText[Prefix.Length..]);
            if (payload.Length < 28)
            {
                return string.Empty;
            }

            byte[] nonce = payload[..12];
            byte[] tag = payload[12..28];
            byte[] cipherBytes = payload[28..];
            byte[] plainBytes = new byte[cipherBytes.Length];

            using var aes = new AesGcm(_key, 16);
            aes.Decrypt(nonce, cipherBytes, tag, plainBytes);
            return Encoding.UTF8.GetString(plainBytes);
        }
        catch
        {
            return string.Empty;
        }
    }
}
