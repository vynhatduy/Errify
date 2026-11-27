using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Models;

namespace Errify.AIIntegration.Infrastructure.AI;

public sealed class DynamicAiSpeechToTextGenerator : IAiSpeechToTextGenerator
{
    private readonly IAiRuntimeSettingsProvider _runtimeSettingsProvider;
    private readonly OpenAiSpeechToTextGenerator _openAiGenerator;
    private readonly FakeAiSpeechToTextGenerator _fakeGenerator;

    public DynamicAiSpeechToTextGenerator(
        IAiRuntimeSettingsProvider runtimeSettingsProvider,
        OpenAiSpeechToTextGenerator openAiGenerator,
        FakeAiSpeechToTextGenerator fakeGenerator)
    {
        _runtimeSettingsProvider = runtimeSettingsProvider;
        _openAiGenerator = openAiGenerator;
        _fakeGenerator = fakeGenerator;
    }

    public async Task<string> TranscribeAsync(
        Stream audioStream,
        string fileName,
        string language,
        CancellationToken cancellationToken = default)
    {
        EffectiveAiSettings effective = await _runtimeSettingsProvider
            .GetEffectiveSettingsAsync(cancellationToken)
            .ConfigureAwait(false);

        IAiSpeechToTextGenerator target = effective.UseRealAi
            ? _openAiGenerator
            : _fakeGenerator;

        return await target.TranscribeAsync(audioStream, fileName, language, cancellationToken).ConfigureAwait(false);
    }
}
