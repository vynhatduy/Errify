using Errify.QuestionBank.Contracts;

namespace Errify.AIIntegration.Application.Abstractions;

public sealed record TutorConversationSummaryDto(
    Guid Id,
    string Title,
    string Mode,
    Guid? SessionId,
    Guid? QuestionId,
    int MessageCount,
    DateTimeOffset UpdatedAtUtc);

public sealed record TutorMessageDto(
    Guid Id,
    string Role,
    string Content,
    DateTimeOffset CreatedAtUtc);

public sealed record TutorConversationDetailDto(
    Guid Id,
    string Title,
    string Mode,
    Guid? SessionId,
    Guid? QuestionId,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    IReadOnlyList<TutorMessageDto> Messages);

public sealed record UserStudyCardDto(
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

public sealed record SaveStudyCardRequest(
    string Title,
    string FrontContent,
    string BackExplanation,
    string? ExampleSentence = null,
    string? ErrorPatternCode = null,
    Guid? SourceConversationId = null);

public sealed record TutorReminderPreferenceDto(
    bool Enabled,
    string ReminderTimeLocal,
    string TimeZoneId,
    DateOnly? LastCompletedPlanDate,
    int CompletedPlanDays);

public sealed record DailyFiveMinuteListeningItemDto(
    string Sentence,
    string FocusErrorPattern,
    string HintVi);

public sealed record DailyFiveMinutePlanDto(
    DateOnly Date,
    bool CompletedToday,
    int CompletedPlanDays,
    int DueStudyCardsCount,
    IReadOnlyList<string> FocusErrorPatterns,
    IReadOnlyList<QuestionPromptContract> PracticeQuestions,
    DailyFiveMinuteListeningItemDto ListeningItem,
    TutorReminderPreferenceDto Reminder);

public sealed record DailyFiveMinuteCompleteResultDto(
    DateOnly Date,
    bool NewlyCompletedToday,
    int AwardedXp,
    int CompletedPlanDays,
    string NextSessionMessage);

public interface ITutorWorkspaceService
{
    Task<IReadOnlyList<TutorConversationSummaryDto>> GetConversationsAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default);

    Task<TutorConversationDetailDto?> GetConversationAsync(
        Guid userId,
        Guid conversationId,
        CancellationToken cancellationToken = default);

    Task<TutorConversationDetailDto> CreateConversationAsync(
        Guid userId,
        string? title,
        string? mode,
        Guid? sessionId,
        Guid? questionId,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteConversationAsync(
        Guid userId,
        Guid conversationId,
        CancellationToken cancellationToken = default);

    Task AppendExchangeAsync(
        Guid userId,
        Guid conversationId,
        string userMessage,
        string assistantMessage,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UserStudyCardDto>> GetStudyCardsAsync(
        Guid userId,
        bool dueOnly = false,
        CancellationToken cancellationToken = default);

    Task<UserStudyCardDto> SaveStudyCardAsync(
        Guid userId,
        SaveStudyCardRequest request,
        CancellationToken cancellationToken = default);

    Task<UserStudyCardDto?> ReviewStudyCardAsync(
        Guid userId,
        Guid cardId,
        bool remembered,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteStudyCardAsync(
        Guid userId,
        Guid cardId,
        CancellationToken cancellationToken = default);

    Task<TutorReminderPreferenceDto> GetReminderPreferenceAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<TutorReminderPreferenceDto> UpdateReminderPreferenceAsync(
        Guid userId,
        bool enabled,
        string reminderTimeLocal,
        string? timeZoneId,
        CancellationToken cancellationToken = default);

    Task<DailyFiveMinutePlanDto> GetDailyFiveMinutePlanAsync(
        Guid userId,
        string? contentLevel = null,
        CancellationToken cancellationToken = default);

    Task<QuestionPromptContract?> GetExtraPracticeQuestionAsync(
        Guid userId,
        string? contentLevel,
        IReadOnlyCollection<Guid>? excludeQuestionIds,
        CancellationToken cancellationToken = default);

    Task<QuestionEvaluationContract?> SubmitDailyPlanPracticeAsync(
        Guid questionId,
        Guid submittedOptionId,
        CancellationToken cancellationToken = default);

    Task<DailyFiveMinuteCompleteResultDto> CompleteDailyPlanAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
