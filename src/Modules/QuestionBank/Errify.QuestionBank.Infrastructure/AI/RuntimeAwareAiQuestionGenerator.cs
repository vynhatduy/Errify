using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Contracts;

namespace Errify.QuestionBank.Infrastructure.AI;

internal sealed class RuntimeAwareAiQuestionGenerator : IAiQuestionGenerator
{
    private readonly FakeAiQuestionGenerator _fakeGenerator;
    private readonly IAiQuestionGeneratorContract _contractGenerator;
    private readonly ContractBackedAiQuestionGenerator _contractAdapter;

    public RuntimeAwareAiQuestionGenerator(
        FakeAiQuestionGenerator fakeGenerator,
        IAiQuestionGeneratorContract contractGenerator)
    {
        _fakeGenerator = fakeGenerator;
        _contractGenerator = contractGenerator;
        _contractAdapter = new ContractBackedAiQuestionGenerator(contractGenerator);
    }

    public string ProviderName => IsFakeMode()
        ? _fakeGenerator.ProviderName
        : _contractGenerator.ProviderName;

    public Task<IReadOnlyList<GeneratedQuestionDraft>> GenerateAsync(
        AiQuestionGenerationRequest request,
        CancellationToken cancellationToken = default)
    {
        return IsFakeMode()
            ? _fakeGenerator.GenerateAsync(request, cancellationToken)
            : _contractAdapter.GenerateAsync(request, cancellationToken);
    }

    private bool IsFakeMode()
    {
        return string.Equals(_contractGenerator.ProviderName, "FakeAiProvider", StringComparison.Ordinal);
    }
}
