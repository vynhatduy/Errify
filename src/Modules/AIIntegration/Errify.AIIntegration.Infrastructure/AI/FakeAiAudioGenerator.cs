using System.Text;
using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Audio;

namespace Errify.AIIntegration.Infrastructure.AI;

public sealed class FakeAiAudioGenerator : IAiAudioGenerator
{
    private static readonly byte[] MinimalMp3Header = [0x49, 0x44, 0x33, 0x03, 0x00, 0xFF, 0xFB, 0x90, 0x64];

    public Task<byte[]> GenerateAudioAsync(
        string text,
        string voiceMode,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        cancellationToken.ThrowIfCancellationRequested();

        string key = AudioKeyHasher.ComputeKey(text, voiceMode);
        byte[] payload = Encoding.UTF8.GetBytes(key);
        byte[] combined = new byte[MinimalMp3Header.Length + payload.Length];
        MinimalMp3Header.CopyTo(combined, 0);
        payload.CopyTo(combined, MinimalMp3Header.Length);

        return Task.FromResult(combined);
    }
}
