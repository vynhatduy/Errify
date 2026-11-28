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

    public async Task<(IReadOnlyList<Question> Items, int TotalCount, int FilteredCount)> SearchPagedAsync(
        string? search,
        ContentLevel? contentLevel,
        QuestionSource? source,
        string? errorPatternCode,
        string? sortBy,
        string? sortDir,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Question> baseQuery = _dbContext.Questions.AsNoTracking();
        int totalCount = await baseQuery.CountAsync(cancellationToken).ConfigureAwait(false);

        IQueryable<Question> filtered = baseQuery;

        if (!string.IsNullOrWhiteSpace(search))
        {
            string pattern = search.Trim().ToLowerInvariant();
            string upperPattern = search.Trim().ToUpperInvariant();
            filtered = filtered.Where(q =>
                q.Content.ToLower().Contains(pattern)
                || q.ExplanationVi.ToLower().Contains(pattern)
                || (q.ExternalKey != null && q.ExternalKey.ToLower().Contains(pattern))
                || q.ErrorPatternCodes.Any(p => p.Value.Contains(upperPattern)));
        }

        if (contentLevel.HasValue)
        {
            ContentLevel levelValue = contentLevel.Value;
            filtered = filtered.Where(q => q.ContentLevel == levelValue);
        }

        if (source.HasValue)
        {
            QuestionSource sourceValue = source.Value;
            filtered = filtered.Where(q => q.Source == sourceValue);
        }

        if (!string.IsNullOrWhiteSpace(errorPatternCode))
        {
            string normalizedCode = errorPatternCode.Trim().ToUpperInvariant();
            filtered = filtered.Where(q => q.ErrorPatternCodes.Any(p => p.Value.Contains(normalizedCode)));
        }

        int filteredCount = await filtered.CountAsync(cancellationToken).ConfigureAwait(false);

        bool ascending = string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase);
        IOrderedQueryable<Question> ordered = (sortBy?.Trim().ToLowerInvariant()) switch
        {
            "content" => ascending
                ? filtered.OrderBy(static q => q.Content).ThenBy(static q => q.Id)
                : filtered.OrderByDescending(static q => q.Content).ThenBy(static q => q.Id),
            "level" => ascending
                ? filtered.OrderBy(static q => q.ContentLevel).ThenByDescending(static q => q.UpdatedAtUtc)
                : filtered.OrderByDescending(static q => q.ContentLevel).ThenByDescending(static q => q.UpdatedAtUtc),
            "source" => ascending
                ? filtered.OrderBy(static q => q.Source).ThenByDescending(static q => q.UpdatedAtUtc)
                : filtered.OrderByDescending(static q => q.Source).ThenByDescending(static q => q.UpdatedAtUtc),
            "createdat" => ascending
                ? filtered.OrderBy(static q => q.CreatedAtUtc).ThenBy(static q => q.Id)
                : filtered.OrderByDescending(static q => q.CreatedAtUtc).ThenBy(static q => q.Id),
            _ => ascending
                ? filtered.OrderBy(static q => q.UpdatedAtUtc).ThenBy(static q => q.Id)
                : filtered.OrderByDescending(static q => q.UpdatedAtUtc).ThenBy(static q => q.Id)
        };

        List<Question> items = await ordered
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return (items, totalCount, filteredCount);
    }

    public void Remove(Question question)
    {
        _dbContext.Questions.Remove(question);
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
