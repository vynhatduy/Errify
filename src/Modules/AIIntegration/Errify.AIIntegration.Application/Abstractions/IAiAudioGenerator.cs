namespace Errify.AIIntegration.Application.Abstractions;

public interface IAiAudioGenerator
{
    Task<byte[]> GenerateAudioAsync(
        string text,
        string voiceMode,
        CancellationToken cancellationToken = default);
}
