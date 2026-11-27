using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Models;
using Errify.QuestionBank.Contracts;

namespace Errify.AIIntegration.Infrastructure.AI;

public sealed class DynamicAiQuestionGenerator : IAiQuestionGeneratorContract
{
    private readonly IAiRuntimeSettingsProvider _runtimeSettingsProvider;
    private readonly OpenAiQuestionGenerator _openAiGenerator;

    public DynamicAiQuestionGenerator(
        IAiRuntimeSettingsProvider runtimeSettingsProvider,
        OpenAiQuestionGenerator openAiGenerator)
    {
        _runtimeSettingsProvider = runtimeSettingsProvider;
        _openAiGenerator = openAiGenerator;
    }

    public string ProviderName
    {
        get
        {
            EffectiveAiSettings snapshot = _runtimeSettingsProvider.GetCurrentSnapshot();
            return snapshot.UseRealAi ? snapshot.Provider : "FakeAiProvider";
        }
    }

    public async Task<IReadOnlyList<AiGeneratedQuestionContract>> GenerateAsync(
        AiQuestionGenerationContractRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        EffectiveAiSettings effective = await _runtimeSettingsProvider
            .GetEffectiveSettingsAsync(cancellationToken)
            .ConfigureAwait(false);

        if (!effective.UseRealAi)
        {
            return LlmQuestionJsonParser.BuildFallbackDrafts(request);
        }

        return await _openAiGenerator.GenerateAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
