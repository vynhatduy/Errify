namespace Errify.Web.Models;

public enum DailyReviewQueueStatusView
{
    Pending = 1,
    Completed = 2
}

public sealed record DailyReviewOptionViewModel(
    Guid OptionId,
    string Text,
    int DisplayOrder);

public sealed record DailyReviewItemViewModel(
    Guid ItemId,
    int OrderIndex,
    string ErrorPatternCode,
    Guid QuestionId,
    string Content,
    string ContentLevel,
    IReadOnlyList<DailyReviewOptionViewModel> Options,
    Guid? SubmittedOptionId = null,
    bool? AnsweredCorrectly = null,
    DateTimeOffset? AnsweredAtUtc = null);

public sealed record DailyReviewQueueViewModel(
    Guid QueueId,
    Guid UserId,
    DateOnly Date,
    DailyReviewQueueStatusView Status,
    int TotalItems,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<DailyReviewItemViewModel> Items,
    string? ContentLevel = null,
    int AnsweredCount = 0);

public sealed record SubmitDailyReviewAnswerViewModel(
    Guid QueueId,
    Guid ItemId,
    Guid QuestionId,
    Guid SubmittedOptionId,
    Guid CorrectOptionId,
    bool IsCorrect,
    string ExplanationVi,
    DailyReviewQueueStatusView QueueStatus,
    int AnsweredCount,
    int TotalItems,
    bool JustCompleted,
    DateTimeOffset AnsweredAtUtc);
