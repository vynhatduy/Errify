using Errify.Learning.Domain.Entities;
using Errify.Learning.Domain.Enums;
using Errify.QuestionBank.Contracts;

namespace Errify.Learning.Application.Models;

public sealed record LearnerAnswerOptionDto(
    Guid OptionId,
    string Text,
    int DisplayOrder);

public sealed record SessionQuestionDto(
    Guid QuestionId,
    int OrderIndex,
    string Content,
    string ContentLevel,
    SessionQuestionStatus Status,
    Guid? SubmittedAnswerOptionId,
    IReadOnlyList<LearnerAnswerOptionDto> Options,
    string? ContributedByName = null);

public sealed record LearningSessionDto(
    Guid SessionId,
    Guid UserId,
    LearningSessionStatus Status,
    int Score,
    int TotalQuestions,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    IReadOnlyList<SessionQuestionDto> Questions,
    LearningSessionMode Mode = LearningSessionMode.Standard,
    Guid? SourceCardId = null);

public sealed record AwardedCardDto(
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

public sealed record SubmitAnswerResultDto(
    Guid SessionId,
    Guid QuestionId,
    Guid SubmittedAnswerOptionId,
    bool IsCorrect,
    string ExplanationVi,
    int CurrentScore,
    LearningSessionStatus SessionStatus,
    IReadOnlyList<AwardedCardDto>? AwardedCards = null,
    Guid? CorrectAnswerOptionId = null,
    int? EarnedXp = null);

internal static class LearningSessionMappings
{
    public static LearningSessionDto ToDto(
        this LearningSession session,
        IReadOnlyDictionary<Guid, QuestionPromptContract> promptsById)
    {
        List<SessionQuestionDto> questions = session.Questions
            .OrderBy(static q => q.OrderIndex)
            .Select(q =>
            {
                promptsById.TryGetValue(q.QuestionId, out QuestionPromptContract? prompt);

                List<LearnerAnswerOptionDto> options = prompt is null
                    ? []
                    : prompt.Options
                        .OrderBy(static o => o.DisplayOrder)
                        .Select(static o => new LearnerAnswerOptionDto(o.OptionId, o.Text, o.DisplayOrder))
                        .ToList();

                return new SessionQuestionDto(
                    q.QuestionId,
                    q.OrderIndex,
                    prompt?.Content ?? string.Empty,
                    prompt?.ContentLevel ?? string.Empty,
                    q.Status,
                    q.SubmittedAnswerOptionId,
                    options,
                    prompt?.ContributedByName);
            })
            .ToList();

        return new LearningSessionDto(
            session.Id,
            session.UserId,
            session.Status,
            session.Score,
            questions.Count,
            session.StartedAtUtc,
            session.CompletedAtUtc,
            questions,
            session.Mode,
            session.SourceCardId);
    }
}
