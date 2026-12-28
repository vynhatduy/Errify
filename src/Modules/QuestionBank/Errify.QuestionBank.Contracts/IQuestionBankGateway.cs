namespace Errify.QuestionBank.Contracts;

public sealed record QuestionOptionContract(
    Guid OptionId,
    string Text,
    int DisplayOrder);

public sealed record QuestionPromptContract(
    Guid QuestionId,
    string Content,
    string ContentLevel,
    IReadOnlyList<QuestionOptionContract> Options,
    string? ContributedByName = null);

public sealed record QuestionEvaluationContract(
    Guid QuestionId,
    Guid SubmittedAnswerOptionId,
    bool IsCorrect,
    string ExplanationVi,
    IReadOnlyList<string> ErrorPatternCodes,
    Guid? CorrectAnswerOptionId = null);

public sealed record QuestionTutorContextContract(
    Guid QuestionId,
    string Content,
    string ContentLevel,
    IReadOnlyList<string> ErrorPatternCodes);

public sealed record ReflexQuestionPromptContract(
    Guid QuestionId,
    string Content,
    string ContentLevel,
    string SignalTag,
    IReadOnlyList<QuestionOptionContract> Options,
    string BaseVerb = "",
    string TenseGroup = "",
    bool IsIrregular = false);

public sealed record ReflexQuestionEvaluationContract(
    Guid QuestionId,
    bool IsCorrect,
    string CorrectAnswer,
    string ExplanationVi,
    IReadOnlyList<string> ErrorPatternCodes);

public interface IQuestionBankGateway
{
    Task<IReadOnlyList<QuestionPromptContract>> GetRandomQuestionsAsync(
        int count,
        string? contentLevel = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QuestionPromptContract>> GetRandomQuestionsAsync(
        int count,
        string? contentLevel,
        IReadOnlyCollection<Guid>? excludeQuestionIds,
        CancellationToken cancellationToken = default) =>
        GetRandomQuestionsAsync(count, contentLevel, cancellationToken);

    Task<IReadOnlyList<QuestionPromptContract>> GetRandomQuestionsByPatternAsync(
        string errorPatternCode,
        int count,
        IReadOnlyCollection<Guid>? excludeQuestionIds = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QuestionPromptContract>> GetRandomQuestionsByPatternAsync(
        string errorPatternCode,
        int count,
        IReadOnlyCollection<Guid>? excludeQuestionIds,
        string? contentLevel,
        CancellationToken cancellationToken = default) =>
        GetRandomQuestionsByPatternAsync(errorPatternCode, count, excludeQuestionIds, cancellationToken);

    Task<IReadOnlyDictionary<Guid, QuestionPromptContract>> GetPromptsByIdsAsync(
        IReadOnlyCollection<Guid> questionIds,
        CancellationToken cancellationToken = default);

    Task<QuestionEvaluationContract?> EvaluateAnswerAsync(
        Guid questionId,
        Guid submittedAnswerOptionId,
        CancellationToken cancellationToken = default);

    Task<QuestionTutorContextContract?> GetTutorContextAsync(
        Guid questionId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ReflexQuestionPromptContract>> GetReflexClusteredQuestionsAsync(
        IReadOnlyList<string>? preferredErrorPatternCodes,
        int clusterCount,
        int questionsPerCluster,
        string? contentLevel = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ReflexQuestionPromptContract>> GetReflexClusteredQuestionsAsync(
        IReadOnlyList<string>? preferredErrorPatternCodes,
        int clusterCount,
        int questionsPerCluster,
        string? contentLevel,
        int? totalQuestions,
        string? tenseGroup,
        CancellationToken cancellationToken = default)
        => GetReflexClusteredQuestionsAsync(
            preferredErrorPatternCodes,
            clusterCount,
            questionsPerCluster,
            contentLevel,
            cancellationToken);

    Task<ReflexQuestionEvaluationContract?> EvaluateReflexAttemptAsync(
        Guid questionId,
        string? submittedText,
        Guid? submittedAnswerOptionId,
        CancellationToken cancellationToken = default);
}
