namespace Errify.AIIntegration.Application.Abstractions;

public interface IAiSecretProtector
{
    string Encrypt(string plaintext);

    string? Decrypt(string? ciphertext);

    string CreateHint(string rawKey);

    string? Mask(string? hintOrRaw);
}
