namespace Errify.Learning.Application.Models;

public sealed record ReflexOptionDto(
    Guid OptionId,
    string Text,
    int DisplayOrder);

public sealed record ReflexItemDto(
    Guid QuestionId,
    string Content,
    string ContentLevel,
    string SignalTag,
    int OrderIndex,
    int AttemptCount,
    bool IsPassed,
    IReadOnlyList<ReflexOptionDto> Options,
    string Phase = "BlockedPast",
    string BaseVerb = "",
    bool IsReviewItem = false);

public sealed record ReflexClusterDto(
    int ClusterIndex,
    string SignalTag,
    IReadOnlyList<ReflexItemDto> Items);

public sealed record ReflexWrongQuestionSummaryDto(
    Guid QuestionId,
    string Content,
    string BaseVerb,
    string SignalTag,
    string CorrectAnswer,
    string RuleVi);

public sealed record ReflexSessionSummaryDto(
    int MixedCorrectCount,
    int MixedTotalCount,
    double MedianResponseTimeSeconds,
    IReadOnlyList<ReflexWrongQuestionSummaryDto> WrongQuestions,
    int FirstAttemptCorrectCount = 0,
    int TotalMainQuestions = 0);

public sealed record ReflexSessionDto(
    Guid SessionId,
    string Status,
    int TotalQuestions,
    int PassedQuestions,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    IReadOnlyList<ReflexClusterDto> Clusters,
    IReadOnlyList<ReflexItemDto>? Items = null,
    ReflexSessionSummaryDto? Summary = null);

public sealed record ReflexAttemptResultDto(
    Guid QuestionId,
    bool IsCorrect,
    bool IsFirstAttempt,
    bool IsUnlockedNext,
    bool IsSessionCompleted,
    string CorrectAnswer,
    string ExplanationVi,
    int TotalQuestions = 0,
    int PassedQuestions = 0,
    ReflexItemDto? AppendedReviewItem = null,
    ReflexSessionSummaryDto? Summary = null);
