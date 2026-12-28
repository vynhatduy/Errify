using Errify.Learning.Application.Abstractions;
using Errify.Learning.Domain.Entities;
using Errify.Learning.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Errify.Learning.Infrastructure.Persistence;

public sealed class LearningSessionRepository : ILearningSessionRepository
{
    private const int XpPerCorrectAnswer = 10;
    private readonly LearningDbContext _dbContext;

    public LearningSessionRepository(LearningDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(LearningSession session, CancellationToken cancellationToken = default)
    {
        await _dbContext.LearningSessions.AddAsync(session, cancellationToken).ConfigureAwait(false);
    }

    public Task<LearningSession?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return _dbContext.LearningSessions
            .Include(static s => s.Questions)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
    }

    public Task<LearningSession?> GetByIdReadOnlyAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return _dbContext.LearningSessions
            .AsNoTracking()
            .Include(static s => s.Questions)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> GetRecentQuestionIdsAsync(
        Guid userId,
        int maxQuestions = 50,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || maxQuestions <= 0)
        {
            return [];
        }

        List<LearningSession> recentSessions = await _dbContext.LearningSessions
            .AsNoTracking()
            .Include(static s => s.Questions)
            .Where(s => s.UserId == userId)
            .OrderByDescending(static s => s.StartedAtUtc)
            .Take(6)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var result = new List<Guid>(maxQuestions);
        var seen = new HashSet<Guid>();

        foreach (LearningSession session in recentSessions)
        {
            foreach (SessionQuestion question in session.Questions.OrderBy(static q => q.OrderIndex))
            {
                if (seen.Add(question.QuestionId))
                {
                    result.Add(question.QuestionId);
                    if (result.Count >= maxQuestions)
                    {
                        return result;
                    }
                }
            }
        }

        return result;
    }

    public async Task<TodayPracticeStats> GetTodayPracticeStatsAsync(
        Guid userId,
        DateTimeOffset startUtc,
        DateTimeOffset endUtc,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            return new TodayPracticeStats(0, 0, 0, 0);
        }

        List<LearningSession> completedToday = await _dbContext.LearningSessions
            .AsNoTracking()
            .Include(static s => s.Questions)
            .Where(s =>
                s.UserId == userId &&
                s.Status == LearningSessionStatus.Completed &&
                s.CompletedAtUtc.HasValue &&
                s.CompletedAtUtc.Value >= startUtc &&
                s.CompletedAtUtc.Value < endUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (completedToday.Count == 0)
        {
            return new TodayPracticeStats(0, 0, 0, 0);
        }

        int questionsAnswered = completedToday.Sum(static s => s.Questions.Count);
        int correctAnswers = completedToday.Sum(static s => Math.Max(0, s.Score));
        int earnedXp = correctAnswers * XpPerCorrectAnswer;

        return new TodayPracticeStats(
            completedToday.Count,
            questionsAnswered,
            correctAnswers,
            earnedXp);
    }
}
