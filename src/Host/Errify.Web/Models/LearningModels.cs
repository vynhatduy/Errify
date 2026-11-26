namespace Errify.Web.Models;

public enum LearningSessionStatusView
{
    Active = 0,
    Completed = 1
}

public enum SessionQuestionStatusView
{
    Pending = 0,
    Correct = 1,
    Incorrect = 2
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
    IReadOnlyList<AnswerOptionViewModel> Options);

public sealed record LearningSessionViewModel(
    Guid SessionId,
    Guid UserId,
    LearningSessionStatusView Status,
    int Score,
    int TotalQuestions,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    IReadOnlyList<SessionQuestionViewModel> Questions);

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
    LearningSessionStatusView SessionStatus);
