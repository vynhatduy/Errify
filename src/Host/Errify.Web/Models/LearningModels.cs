namespace Errify.Web.Models;

public enum LearningSessionStatusView
{
    Active = 1,
    Completed = 2
}

public enum LearningSessionModeView
{
    Standard = 0,
    CardPractice = 1
}

public enum SessionQuestionStatusView
{
    Pending = 1,
    Correct = 2,
    Incorrect = 3
}

/// <summary>
/// INV-01 (Dumb Client): Option view model contains only non-privileged prompt text.
/// </summary>
public sealed record AnswerOptionViewModel(
    Guid OptionId,
    string Text,
    int DisplayOrder);

/// <summary>
/// INV-01 (Dumb Client): Question view model never contains answer keys or explanations.
/// </summary>
public sealed record SessionQuestionViewModel(
    Guid QuestionId,
    int OrderIndex,
    string Content,
    string ContentLevel,
    SessionQuestionStatusView Status,
    Guid? SubmittedAnswerOptionId,
    IReadOnlyList<AnswerOptionViewModel> Options,
    string? ContributedByName = null);

public sealed record LearningSessionViewModel(
    Guid SessionId,
    Guid UserId,
    LearningSessionStatusView Status,
    int Score,
    int TotalQuestions,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    IReadOnlyList<SessionQuestionViewModel> Questions,
    LearningSessionModeView Mode = LearningSessionModeView.Standard,
    Guid? SourceCardId = null);

public sealed record AwardedCardViewModel(
    Guid CardId,
    string Code,
    string Title,
    string Description,
    int Category,
    int Rarity,
    string IconKey,
    bool IsFirstTime,
    int NewQuantity,
    long RecipientNumber);

/// <summary>
/// Returned exclusively by the Backend after evaluating a submitted answer.
/// </summary>
public sealed record SubmitAnswerResultViewModel(
    Guid SessionId,
    Guid QuestionId,
    Guid SubmittedAnswerOptionId,
    bool IsCorrect,
    string ExplanationVi,
    int CurrentScore,
    LearningSessionStatusView SessionStatus,
    IReadOnlyList<AwardedCardViewModel>? AwardedCards = null,
    Guid? CorrectAnswerOptionId = null,
    int? EarnedXp = null);

public sealed record GuestQuotaViewModel(
    int UsedAttempts,
    int MaxAttempts,
    int RemainingAttempts,
    bool IsLimitReached);

public sealed record GuestQuestionPromptViewModel(
    Guid QuestionId,
    string Content,
    string ContentLevel,
    IReadOnlyList<AnswerOptionViewModel> Options,
    string? ContributedByName = null);

public sealed record GuestPracticeQuestionsViewModel(
    IReadOnlyList<GuestQuestionPromptViewModel> Questions,
    GuestQuotaViewModel Quota);

public sealed record GuestEvaluateResultViewModel(
    Guid QuestionId,
    Guid SubmittedAnswerOptionId,
    bool IsCorrect,
    string ExplanationVi,
    int UsedAttempts,
    int MaxAttempts,
    int RemainingAttempts,
    bool RequiresLoginAfterThis,
    Guid? CorrectAnswerOptionId = null);

public sealed record ReflexOptionViewModel(
    Guid OptionId,
    string Text,
    int DisplayOrder);

public sealed record ReflexItemViewModel(
    Guid QuestionId,
    string Content,
    string ContentLevel,
    string SignalTag,
    int OrderIndex,
    int AttemptCount,
    bool IsPassed,
    IReadOnlyList<ReflexOptionViewModel> Options);

public sealed record ReflexClusterViewModel(
    int ClusterIndex,
    string SignalTag,
    IReadOnlyList<ReflexItemViewModel> Items);

public sealed record ReflexSessionViewModel(
    Guid SessionId,
    string Status,
    int TotalQuestions,
    int PassedQuestions,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    IReadOnlyList<ReflexClusterViewModel> Clusters);

public sealed record ReflexAttemptResultViewModel(
    Guid QuestionId,
    bool IsCorrect,
    bool IsFirstAttempt,
    bool IsUnlockedNext,
    bool IsSessionCompleted,
    string CorrectAnswer,
    string ExplanationVi);
