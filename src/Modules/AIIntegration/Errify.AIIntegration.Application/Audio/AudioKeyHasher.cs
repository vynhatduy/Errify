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

    public static string ComputeScopedKey(
        string text,
        string? voiceMode,
        bool useRealAi,
        string? provider,
        string? ttsModel)
    {
        string normalizedText = text.Trim();
        string normalizedVoice = NormalizeVoice(voiceMode);
        string mode = useRealAi ? "real" : "fake";
        string normalizedProvider = useRealAi
            ? (string.IsNullOrWhiteSpace(provider) ? "openai" : provider.Trim().ToLowerInvariant())
            : "fake";
        string normalizedModel = useRealAi
            ? (string.IsNullOrWhiteSpace(ttsModel) ? "tts-1" : ttsModel.Trim().ToLowerInvariant())
            : "fake-wav-v2";

        string rawInput = $"v2|{mode}|{normalizedProvider}|{normalizedModel}|{normalizedVoice}|{normalizedText}";
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(rawInput));

        return $"tts:v2:{Convert.ToHexString(hash).ToLowerInvariant()}";
    }

    public static string DetectAudioContentType(ReadOnlySpan<byte> audioBytes)
    {
        if (audioBytes.Length >= 12 &&
            audioBytes[0] == (byte)'R' &&
            audioBytes[1] == (byte)'I' &&
            audioBytes[2] == (byte)'F' &&
            audioBytes[3] == (byte)'F' &&
            audioBytes[8] == (byte)'W' &&
            audioBytes[9] == (byte)'A' &&
            audioBytes[10] == (byte)'V' &&
            audioBytes[11] == (byte)'E')
        {
            return "audio/wav";
        }

        return "audio/mpeg";
    }
}
