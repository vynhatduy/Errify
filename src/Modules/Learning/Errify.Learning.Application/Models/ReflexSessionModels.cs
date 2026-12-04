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
    IReadOnlyList<ReflexOptionDto> Options);

public sealed record ReflexClusterDto(
    int ClusterIndex,
    string SignalTag,
    IReadOnlyList<ReflexItemDto> Items);

public sealed record ReflexSessionDto(
    Guid SessionId,
    string Status,
    int TotalQuestions,
    int PassedQuestions,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    IReadOnlyList<ReflexClusterDto> Clusters);

public sealed record ReflexAttemptResultDto(
    Guid QuestionId,
    bool IsCorrect,
    bool IsFirstAttempt,
    bool IsUnlockedNext,
    bool IsSessionCompleted,
    string CorrectAnswer,
    string ExplanationVi);
