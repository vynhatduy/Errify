using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Errify.QuestionBank.Infrastructure.Persistence;

public sealed class QuestionRepository : IQuestionRepository
{
    private readonly QuestionBankDbContext _dbContext;

    public QuestionRepository(QuestionBankDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(Question question, CancellationToken cancellationToken = default)
    {
        await _dbContext.Questions.AddAsync(question, cancellationToken).ConfigureAwait(false);
    }

    public async Task AddRangeAsync(IReadOnlyCollection<Question> questions, CancellationToken cancellationToken = default)
    {
        await _dbContext.Questions.AddRangeAsync(questions, cancellationToken).ConfigureAwait(false);
    }

    public Task<Question?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return _dbContext.Questions
            .FirstOrDefaultAsync(q => q.Id == id, cancellationToken);
    }

    public Task<Question?> GetByExternalKeyAsync(string externalKey, CancellationToken cancellationToken = default)
    {
        return _dbContext.Questions
            .FirstOrDefaultAsync(q => q.ExternalKey == externalKey, cancellationToken);
    }

    public async Task<IReadOnlyList<Question>> ListAsync(
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Questions
            .AsNoTracking()
            .OrderByDescending(static q => q.CreatedAtUtc)
            .ThenBy(static q => q.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<AdminQuestionStatsDto> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        var sourceCounts = await _dbContext.Questions
            .AsNoTracking()
            .GroupBy(static q => q.Source)
            .Select(static g => new { Source = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var levelCounts = await _dbContext.Questions
            .AsNoTracking()
            .GroupBy(static q => q.ContentLevel)
            .Select(static g => new { Level = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        int manualCount = sourceCounts.FirstOrDefault(static x => x.Source == QuestionSource.Manual)?.Count ?? 0;
        int jsonImportCount = sourceCounts.FirstOrDefault(static x => x.Source == QuestionSource.JsonImport)?.Count ?? 0;
        int aiGeneratedCount = sourceCounts.FirstOrDefault(static x => x.Source == QuestionSource.AiGenerated)?.Count ?? 0;
        int totalQuestions = sourceCounts.Sum(static x => x.Count);

        var byLevel = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (ContentLevel level in Enum.GetValues<ContentLevel>())
        {
            int count = levelCounts.FirstOrDefault(x => x.Level == level)?.Count ?? 0;
            byLevel[level.ToString()] = count;
        }

        return new AdminQuestionStatsDto(
            totalQuestions,
            manualCount,
            jsonImportCount,
            aiGeneratedCount,
            byLevel);
    }
}
