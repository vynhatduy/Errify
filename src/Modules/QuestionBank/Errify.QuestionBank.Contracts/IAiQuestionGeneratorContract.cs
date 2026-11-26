namespace Errify.QuestionBank.Contracts;

public sealed record AiQuestionOptionContract(string Text, bool IsCorrect);

public sealed record AiQuestionGenerationContractRequest(
    string ErrorPatternCode,
    string ContentLevel,
    int Count,
    string? Topic = null);

public sealed record AiGeneratedQuestionContract(
    string Content,
    string ContentLevel,
    string ExplanationVi,
    IReadOnlyList<AiQuestionOptionContract> Options,
    IReadOnlyList<string> ErrorPatternCodes);

public interface IAiQuestionGeneratorContract
{
    string ProviderName { get; }

    Task<IReadOnlyList<AiGeneratedQuestionContract>> GenerateAsync(
        AiQuestionGenerationContractRequest request,
        CancellationToken cancellationToken = default);
}
