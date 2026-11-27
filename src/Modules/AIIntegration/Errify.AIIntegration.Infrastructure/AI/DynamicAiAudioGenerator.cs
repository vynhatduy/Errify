using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Models;

namespace Errify.AIIntegration.Infrastructure.AI;

public sealed class DynamicAiAudioGenerator : IAiAudioGenerator
{
    private readonly IAiRuntimeSettingsProvider _runtimeSettingsProvider;
    private readonly OpenAiAudioGenerator _openAiGenerator;
    private readonly FakeAiAudioGenerator _fakeGenerator;

    public DynamicAiAudioGenerator(
        IAiRuntimeSettingsProvider runtimeSettingsProvider,
        OpenAiAudioGenerator openAiGenerator,
        FakeAiAudioGenerator fakeGenerator)
    {
        _runtimeSettingsProvider = runtimeSettingsProvider;
        _openAiGenerator = openAiGenerator;
        _fakeGenerator = fakeGenerator;
    }

    public async Task<byte[]> GenerateAudioAsync(
        string text,
        string voiceMode,
        CancellationToken cancellationToken = default)
    {
        EffectiveAiSettings effective = await _runtimeSettingsProvider
            .GetEffectiveSettingsAsync(cancellationToken)
            .ConfigureAwait(false);

        IAiAudioGenerator target = effective.UseRealAi
            ? _openAiGenerator
            : _fakeGenerator;

        return await target.GenerateAudioAsync(text, voiceMode, cancellationToken).ConfigureAwait(false);
    }
}
