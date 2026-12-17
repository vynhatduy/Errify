using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Domain.Entities;
using Errify.AIIntegration.Infrastructure.Persistence;
using Errify.ErrorAnalysis.Contracts;
using Errify.QuestionBank.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Errify.AIIntegration.Infrastructure.Tutor;

public sealed class TutorWorkspaceService : ITutorWorkspaceService
{
    private const int DailyPlanXpReward = 50;

    private static readonly Dictionary<string, (string Sentence, string HintVi)> ListeningTemplatesByPattern = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PERFECT_TENSE"] = (
            "She has worked at this design studio since 2022.",
            "Chú ý thì hiện tại hoàn thành với mốc thời gian 'since 2022'."),
        ["PERFECT_VS_PAST_SIMPLE"] = (
            "We have finished three modules this week, and we completed the first one yesterday.",
            "Phân biệt hiện tại hoàn thành ('this week') và quá khứ đơn ('yesterday')."),
        ["ARTICLE"] = (
            "An experienced mentor gave me a useful tip before the interview.",
            "Lắng nghe mạo từ 'an', 'a' và 'the' trước từng cụm danh từ."),
        ["COPULA_BE"] = (
            "The new customer support software is much faster than the old system.",
            "Chú ý động từ to-be 'is' hòa hợp với chủ ngữ số ít."),
        ["PREPOSITION_USAGE"] = (
            "Our study group will meet in room two hundred four at nine o'clock.",
            "Chú ý giới từ chỉ nơi chốn 'in' và thời gian 'at'.")
    };

    private readonly AiIntegrationDbContext _dbContext;
    private readonly IErrorAnalysisGateway _errorAnalysisGateway;
    private readonly IQuestionBankGateway _questionBankGateway;
    private readonly TimeProvider _timeProvider;

    public TutorWorkspaceService(
        AiIntegrationDbContext dbContext,
        IErrorAnalysisGateway errorAnalysisGateway,
        IQuestionBankGateway questionBankGateway,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _errorAnalysisGateway = errorAnalysisGateway;
        _questionBankGateway = questionBankGateway;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<TutorConversationSummaryDto>> GetConversationsAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        int safeLimit = Math.Clamp(limit, 1, 50);
        return await _dbContext.TutorConversations
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderByDescending(static c => c.UpdatedAtUtc)
            .Take(safeLimit)
            .Select(static c => new TutorConversationSummaryDto(
                c.Id,
                c.Title,
                c.Mode,
                c.SessionId,
                c.QuestionId,
                c.Messages.Count,
                c.UpdatedAtUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<TutorConversationDetailDto?> GetConversationAsync(
        Guid userId,
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        TutorConversation? conv = await _dbContext.TutorConversations
            .AsNoTracking()
            .Include(static c => c.Messages)
            .FirstOrDefaultAsync(c => c.Id == conversationId && c.UserId == userId, cancellationToken)
            .ConfigureAwait(false);

        return conv is null ? null : ToDetailDto(conv);
    }

    public async Task<TutorConversationDetailDto> CreateConversationAsync(
        Guid userId,
        string? title,
        string? mode,
        Guid? sessionId,
        Guid? questionId,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        TutorConversation conv = TutorConversation.Create(
            Guid.NewGuid(),
            userId,
            title,
            mode,
            sessionId,
            questionId,
            now);

        await _dbContext.TutorConversations.AddAsync(conv, cancellationToken).ConfigureAwait(false);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ToDetailDto(conv);
    }

    public async Task<bool> DeleteConversationAsync(
        Guid userId,
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        TutorConversation? conv = await _dbContext.TutorConversations
            .FirstOrDefaultAsync(c => c.Id == conversationId && c.UserId == userId, cancellationToken)
            .ConfigureAwait(false);

        if (conv is null)
        {
            return false;
        }

        _dbContext.TutorConversations.Remove(conv);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    public async Task AppendExchangeAsync(
        Guid userId,
        Guid conversationId,
        string userMessage,
        string assistantMessage,
        CancellationToken cancellationToken = default)
    {
        TutorConversation? conv = await _dbContext.TutorConversations
            .Include(static c => c.Messages)
            .FirstOrDefaultAsync(c => c.Id == conversationId && c.UserId == userId, cancellationToken)
            .ConfigureAwait(false);

        if (conv is null)
        {
            return;
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        if (!string.IsNullOrWhiteSpace(userMessage))
        {
            conv.AppendMessage("user", userMessage, now);
        }

        if (!string.IsNullOrWhiteSpace(assistantMessage))
        {
            conv.AppendMessage("assistant", assistantMessage, now.AddMilliseconds(1));
        }

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<UserStudyCardDto>> GetStudyCardsAsync(
        Guid userId,
        bool dueOnly = false,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        IQueryable<UserStudyCard> query = _dbContext.UserStudyCards
            .AsNoTracking()
            .Where(c => c.UserId == userId);

        if (dueOnly)
        {
            query = query.Where(c => c.NextReviewAtUtc <= now);
        }

        List<UserStudyCard> cards = await query
            .OrderBy(static c => c.NextReviewAtUtc)
            .Take(100)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return cards.Select(c => ToCardDto(c, now)).ToList();
    }

    public async Task<UserStudyCardDto> SaveStudyCardAsync(
        Guid userId,
        SaveStudyCardRequest request,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        UserStudyCard card = UserStudyCard.Create(
            Guid.NewGuid(),
            userId,
            request.Title,
            request.FrontContent,
            request.BackExplanation,
            request.ExampleSentence,
            request.ErrorPatternCode,
            request.SourceConversationId,
            now);

        await _dbContext.UserStudyCards.AddAsync(card, cancellationToken).ConfigureAwait(false);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ToCardDto(card, now);
    }

    public async Task<UserStudyCardDto?> ReviewStudyCardAsync(
        Guid userId,
        Guid cardId,
        bool remembered,
        CancellationToken cancellationToken = default)
    {
        UserStudyCard? card = await _dbContext.UserStudyCards
            .FirstOrDefaultAsync(c => c.Id == cardId && c.UserId == userId, cancellationToken)
            .ConfigureAwait(false);

        if (card is null)
        {
            return null;
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        card.RecordReview(remembered, now);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ToCardDto(card, now);
    }

    public async Task<bool> DeleteStudyCardAsync(
        Guid userId,
        Guid cardId,
        CancellationToken cancellationToken = default)
    {
        UserStudyCard? card = await _dbContext.UserStudyCards
            .FirstOrDefaultAsync(c => c.Id == cardId && c.UserId == userId, cancellationToken)
            .ConfigureAwait(false);

        if (card is null)
        {
            return false;
        }

        _dbContext.UserStudyCards.Remove(card);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    public async Task<TutorReminderPreferenceDto> GetReminderPreferenceAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        UserTutorReminderPreference? pref = await _dbContext.UserTutorReminderPreferences
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken)
            .ConfigureAwait(false);

        return pref is null
            ? new TutorReminderPreferenceDto(false, "20:00", "Asia/Ho_Chi_Minh", null, 0)
            : ToReminderDto(pref);
    }

    public async Task<TutorReminderPreferenceDto> UpdateReminderPreferenceAsync(
        Guid userId,
        bool enabled,
        string reminderTimeLocal,
        string? timeZoneId,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        UserTutorReminderPreference? pref = await _dbContext.UserTutorReminderPreferences
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken)
            .ConfigureAwait(false);

        if (pref is null)
        {
            pref = UserTutorReminderPreference.Create(
                Guid.NewGuid(),
                userId,
                enabled,
                reminderTimeLocal,
                timeZoneId,
                now);
            await _dbContext.UserTutorReminderPreferences.AddAsync(pref, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            pref.Update(enabled, reminderTimeLocal, timeZoneId, now);
        }

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ToReminderDto(pref);
    }

    public async Task<DailyFiveMinutePlanDto> GetDailyFiveMinutePlanAsync(
        Guid userId,
        string? contentLevel = null,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        DateOnly today = DateOnly.FromDateTime(now.UtcDateTime);

        IReadOnlyList<UserTopErrorContract> topErrors = await _errorAnalysisGateway
            .GetTopErrorsAsync(userId, 3, cancellationToken)
            .ConfigureAwait(false);

        int dueCards = await _dbContext.UserStudyCards
            .AsNoTracking()
            .CountAsync(c => c.UserId == userId && c.NextReviewAtUtc <= now, cancellationToken)
            .ConfigureAwait(false);

        TutorReminderPreferenceDto reminder = await GetReminderPreferenceAsync(userId, cancellationToken)
            .ConfigureAwait(false);

        List<string> focusPatterns = topErrors.Select(static e => e.ErrorPatternCode).ToList();
        var practiceQuestions = new List<QuestionPromptContract>(3);
        var usedIds = new HashSet<Guid>();

        foreach (string pattern in focusPatterns)
        {
            if (practiceQuestions.Count >= 3)
            {
                break;
            }

            IReadOnlyList<QuestionPromptContract> byPattern = string.IsNullOrWhiteSpace(contentLevel)
                ? await _questionBankGateway.GetRandomQuestionsByPatternAsync(pattern, 2, usedIds, cancellationToken).ConfigureAwait(false)
                : await _questionBankGateway.GetRandomQuestionsByPatternAsync(pattern, 2, usedIds, contentLevel, cancellationToken).ConfigureAwait(false);

            foreach (QuestionPromptContract q in byPattern)
            {
                if (practiceQuestions.Count < 3 && usedIds.Add(q.QuestionId))
                {
                    practiceQuestions.Add(q);
                }
            }
        }

        if (practiceQuestions.Count < 3)
        {
            IReadOnlyList<QuestionPromptContract> fallback = await _questionBankGateway
                .GetRandomQuestionsAsync(3 - practiceQuestions.Count, contentLevel, cancellationToken)
                .ConfigureAwait(false);

            foreach (QuestionPromptContract q in fallback)
            {
                if (practiceQuestions.Count < 3 && usedIds.Add(q.QuestionId))
                {
                    practiceQuestions.Add(q);
                }
            }
        }

        string primaryPattern = focusPatterns.FirstOrDefault() ?? "GENERAL_GRAMMAR";
        DailyFiveMinuteListeningItemDto listening = BuildListeningItem(primaryPattern);

        return new DailyFiveMinutePlanDto(
            today,
            CompletedToday: reminder.LastCompletedPlanDate == today,
            CompletedPlanDays: reminder.CompletedPlanDays,
            DueStudyCardsCount: dueCards,
            FocusErrorPatterns: focusPatterns,
            PracticeQuestions: practiceQuestions,
            ListeningItem: listening,
            Reminder: reminder);
    }

    public async Task<QuestionPromptContract?> GetExtraPracticeQuestionAsync(
        Guid userId,
        string? contentLevel,
        IReadOnlyCollection<Guid>? excludeQuestionIds,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<UserTopErrorContract> topErrors = await _errorAnalysisGateway
            .GetTopErrorsAsync(userId, 3, cancellationToken)
            .ConfigureAwait(false);

        foreach (UserTopErrorContract error in topErrors)
        {
            IReadOnlyList<QuestionPromptContract> byPattern = string.IsNullOrWhiteSpace(contentLevel)
                ? await _questionBankGateway.GetRandomQuestionsByPatternAsync(error.ErrorPatternCode, 1, excludeQuestionIds, cancellationToken).ConfigureAwait(false)
                : await _questionBankGateway.GetRandomQuestionsByPatternAsync(error.ErrorPatternCode, 1, excludeQuestionIds, contentLevel, cancellationToken).ConfigureAwait(false);

            if (byPattern.Count > 0)
            {
                return byPattern[0];
            }
        }

        IReadOnlyList<QuestionPromptContract> random = await _questionBankGateway
            .GetRandomQuestionsAsync(1, contentLevel, cancellationToken)
            .ConfigureAwait(false);
        return random.FirstOrDefault();
    }

    public Task<QuestionEvaluationContract?> SubmitDailyPlanPracticeAsync(
        Guid questionId,
        Guid submittedOptionId,
        CancellationToken cancellationToken = default) =>
        _questionBankGateway.EvaluateAnswerAsync(questionId, submittedOptionId, cancellationToken);

    public async Task<DailyFiveMinuteCompleteResultDto> CompleteDailyPlanAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        DateOnly today = DateOnly.FromDateTime(now.UtcDateTime);

        UserTutorReminderPreference? pref = await _dbContext.UserTutorReminderPreferences
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken)
            .ConfigureAwait(false);

        if (pref is null)
        {
            pref = UserTutorReminderPreference.Create(
                Guid.NewGuid(),
                userId,
                enabled: false,
                reminderTimeLocal: "20:00",
                timeZoneId: "Asia/Ho_Chi_Minh",
                now);
            await _dbContext.UserTutorReminderPreferences.AddAsync(pref, cancellationToken).ConfigureAwait(false);
        }

        bool newlyCompleted = pref.MarkPlanCompleted(today, now);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        string reminderHint = pref.Enabled
            ? $"Hẹn gặp lại bạn vào {pref.ReminderTimeLocal} ngày mai để giữ chuỗi học nhé!"
            : "Hẹn gặp lại bạn vào ngày mai! Bật nhắc giờ học để không bỏ lỡ chuỗi nhé.";

        return new DailyFiveMinuteCompleteResultDto(
            today,
            newlyCompleted,
            newlyCompleted ? DailyPlanXpReward : 0,
            pref.CompletedPlanDays,
            reminderHint);
    }

    private static DailyFiveMinuteListeningItemDto BuildListeningItem(string primaryPattern)
    {
        if (ListeningTemplatesByPattern.TryGetValue(primaryPattern, out (string Sentence, string HintVi) matched))
        {
            return new DailyFiveMinuteListeningItemDto(matched.Sentence, primaryPattern, matched.HintVi);
        }

        return new DailyFiveMinuteListeningItemDto(
            "Consistent five-minute practice every day builds strong English fluency.",
            primaryPattern,
            "Nghe kỹ nhịp câu và chú ý động từ số ít 'builds' đi với chủ ngữ danh động từ.");
    }

    private static TutorConversationDetailDto ToDetailDto(TutorConversation conv) =>
        new(
            conv.Id,
            conv.Title,
            conv.Mode,
            conv.SessionId,
            conv.QuestionId,
            conv.CreatedAtUtc,
            conv.UpdatedAtUtc,
            conv.Messages
                .OrderBy(static m => m.CreatedAtUtc)
                .Select(static m => new TutorMessageDto(m.Id, m.Role, m.Content, m.CreatedAtUtc))
                .ToList());

    private static UserStudyCardDto ToCardDto(UserStudyCard c, DateTimeOffset now) =>
        new(
            c.Id,
            c.Title,
            c.FrontContent,
            c.BackExplanation,
            c.ExampleSentence,
            c.ErrorPatternCode,
            c.IntervalDays,
            c.RepetitionCount,
            c.NextReviewAtUtc,
            c.NextReviewAtUtc <= now,
            c.CreatedAtUtc);

    private static TutorReminderPreferenceDto ToReminderDto(UserTutorReminderPreference p) =>
        new(p.Enabled, p.ReminderTimeLocal, p.TimeZoneId, p.LastCompletedPlanDate, p.CompletedPlanDays);
}
