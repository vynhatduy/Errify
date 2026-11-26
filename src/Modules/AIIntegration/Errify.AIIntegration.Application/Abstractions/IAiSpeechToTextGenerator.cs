namespace Errify.AIIntegration.Application.Abstractions;

public interface IAiSpeechToTextGenerator
{
    Task<string> TranscribeAsync(
        Stream audioStream,
        string fileName,
        string language,
        CancellationToken cancellationToken = default);
}
