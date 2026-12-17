namespace Errify.Web.Models;

public sealed record TutorChatTurnViewModel(string Role, string Content);

public sealed record TutorConversationSummaryViewModel(
    Guid Id,
    string Title,
    string Mode,
    Guid? SessionId,
    Guid? QuestionId,
    int MessageCount,
    DateTimeOffset UpdatedAtUtc);

public sealed record TutorMessageViewModel(
    Guid Id,
    string Role,
    string Content,
    DateTimeOffset CreatedAtUtc);

public sealed record TutorConversationDetailViewModel(
    Guid Id,
    string Title,
    string Mode,
    Guid? SessionId,
    Guid? QuestionId,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    IReadOnlyList<TutorMessageViewModel> Messages);

public sealed record UserStudyCardViewModel(
    Guid Id,
    string Title,
    string FrontContent,
    string BackExplanation,
    string? ExampleSentence,
    string? ErrorPatternCode,
    int IntervalDays,
    int RepetitionCount,
    DateTimeOffset NextReviewAtUtc,
    bool IsDue,
    DateTimeOffset CreatedAtUtc);

public sealed record TutorReminderPreferenceViewModel(
    bool Enabled,
    string ReminderTimeLocal,
    string TimeZoneId,
    DateOnly? LastCompletedPlanDate,
    int CompletedPlanDays);

public sealed record DailyFiveMinuteListeningItemViewModel(
    string Sentence,
    string FocusErrorPattern,
    string HintVi);

public sealed record DailyPlanQuestionOptionViewModel(
    Guid OptionId,
    string Text,
    int DisplayOrder);

public sealed record DailyPlanQuestionViewModel(
    Guid QuestionId,
    string Content,
    string ContentLevel,
    IReadOnlyList<DailyPlanQuestionOptionViewModel> Options);

public sealed record DailyFiveMinutePlanViewModel(
    DateOnly Date,
    bool CompletedToday,
    int CompletedPlanDays,
    int DueStudyCardsCount,
    IReadOnlyList<string> FocusErrorPatterns,
    IReadOnlyList<DailyPlanQuestionViewModel> PracticeQuestions,
    DailyFiveMinuteListeningItemViewModel ListeningItem,
    TutorReminderPreferenceViewModel Reminder);

public sealed record DailyPlanPracticeEvaluationViewModel(
    Guid QuestionId,
    bool IsCorrect,
    Guid? CorrectAnswerOptionId,
    string ExplanationVi,
    IReadOnlyList<string> ErrorPatternCodes);

public sealed record DailyFiveMinuteCompleteResultViewModel(
    DateOnly Date,
    bool NewlyCompletedToday,
    int AwardedXp,
    int CompletedPlanDays,
    string NextSessionMessage);
