using Errify.Learning.Domain.Entities;

namespace Errify.Learning.Application.Abstractions;

public sealed record TodayPracticeStats(
    int CompletedSessionsCount,
    int QuestionsAnswered,
    int CorrectAnswers,
    int EarnedXp);

public interface ILearningSessionRepository
{
    Task AddAsync(LearningSession session, CancellationToken cancellationToken = default);

    Task<LearningSession?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<LearningSession?> GetByIdReadOnlyAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetRecentQuestionIdsAsync(
        Guid userId,
        int maxQuestions = 50,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    Task<TodayPracticeStats> GetTodayPracticeStatsAsync(
        Guid userId,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new TodayPracticeStats(0, 0, 0, 0));
}
