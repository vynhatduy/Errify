namespace Errify.QuestionBank.Application.Models;

public sealed record AdminReflexQuestionDto(
    Guid Id,
    string SentenceTemplate,
    string BaseVerb,
    string CorrectAnswer,
    string SignalTag,
    string TenseGroup,
    string RuleVi,
    bool IsIrregular,
    string? ExternalKey,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record AdminReflexQuestionPageDto(
    IReadOnlyList<AdminReflexQuestionDto> Items,
    int TotalCount,
    int Page,
    int PageSize);

public sealed record ImportReflexQuestionErrorDto(
    int Index,
    string Message);

public sealed record ImportReflexQuestionsResultDto(
    int ImportedCount,
    int SkippedDuplicateCount,
    IReadOnlyList<ImportReflexQuestionErrorDto> Errors);
