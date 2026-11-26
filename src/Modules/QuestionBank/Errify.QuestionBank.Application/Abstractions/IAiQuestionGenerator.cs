using Errify.QuestionBank.Application.Models;

namespace Errify.QuestionBank.Application.Abstractions;

public interface IAiQuestionGenerator
{
    string ProviderName { get; }

    Task<IReadOnlyList<GeneratedQuestionDraft>> GenerateAsync(
        AiQuestionGenerationRequest request,
        CancellationToken cancellationToken = default);
}
