using System.Security.Cryptography;

namespace Errify.Identity.Application.Security;

public static class OtpCodeGenerator
{
    public static string GenerateNumericOtp(int digits = 6)
    {
        if (digits <= 0 || digits > 9)
        {
            throw new ArgumentOutOfRangeException(nameof(digits));
        }

        int max = (int)Math.Pow(10, digits);
        int code = RandomNumberGenerator.GetInt32(0, max);
        return code.ToString($"D{digits}");
    }

    public static string? MaskSecret(string? secret)
    {
        if (string.IsNullOrWhiteSpace(secret))
        {
            return null;
        }

        string trimmed = secret.Trim();
        if (trimmed.Length <= 4)
        {
            return "****";
        }

        return $"****{trimmed[^4..]}";
    }
}
