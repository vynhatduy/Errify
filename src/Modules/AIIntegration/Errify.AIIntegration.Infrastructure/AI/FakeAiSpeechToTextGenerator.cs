using Errify.AIIntegration.Application.Abstractions;

namespace Errify.AIIntegration.Infrastructure.AI;

public sealed class FakeAiSpeechToTextGenerator : IAiSpeechToTextGenerator
{
    public Task<string> TranscribeAsync(
        Stream audioStream,
        string fileName,
        string language,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(audioStream);
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult("She walks to school every morning.");
    }
}
