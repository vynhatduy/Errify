using System.Security.Cryptography;
using System.Text;

namespace Errify.AIIntegration.Application.Audio;

public static class AudioKeyHasher
{
    public const string DefaultVoice = "alloy";

    public static string NormalizeVoice(string? voiceMode)
    {
        return string.IsNullOrWhiteSpace(voiceMode)
            ? DefaultVoice
            : voiceMode.Trim().ToLowerInvariant();
    }

    public static string ComputeKey(string text, string? voiceMode)
    {
        string normalizedText = text.Trim();
        string normalizedVoice = NormalizeVoice(voiceMode);
        string rawInput = $"{normalizedVoice}:{normalizedText}";
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(rawInput));

        return $"tts:{Convert.ToHexString(hash).ToLowerInvariant()}";
    }
}
