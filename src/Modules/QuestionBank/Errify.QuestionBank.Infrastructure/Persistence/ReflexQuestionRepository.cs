using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Errify.QuestionBank.Infrastructure.Persistence;

public sealed class ReflexQuestionRepository : IReflexQuestionRepository
{
    private readonly QuestionBankDbContext _dbContext;

    public ReflexQuestionRepository(QuestionBankDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<(IReadOnlyList<ReflexQuestion> Items, int TotalCount)> GetPagedAsync(
        string? signalTag,
        ReflexTenseGroup? tenseGroup,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        IQueryable<ReflexQuestion> query = _dbContext.ReflexQuestions.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(signalTag))
        {
            string normalizedTag = signalTag.Trim();
            query = query.Where(r => EF.Functions.ILike(r.SignalTag, normalizedTag));
        }

        if (tenseGroup.HasValue)
        {
            ReflexTenseGroup target = tenseGroup.Value;
            query = query.Where(r => r.TenseGroup == target);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            string pattern = $"%{search.Trim()}%";
            query = query.Where(r =>
                EF.Functions.ILike(r.SentenceTemplate, pattern) ||
                EF.Functions.ILike(r.BaseVerb, pattern) ||
                EF.Functions.ILike(r.CorrectAnswer, pattern) ||
                EF.Functions.ILike(r.SignalTag, pattern) ||
                EF.Functions.ILike(r.RuleVi, pattern));
        }

        int totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        List<ReflexQuestion> items = await query
            .OrderBy(static r => r.TenseGroup)
            .ThenBy(static r => r.SignalTag)
            .ThenBy(static r => r.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return (items, totalCount);
    }

    public async Task<ReflexQuestion?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.ReflexQuestions
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlySet<string>> GetExistingExternalKeysAsync(
        IReadOnlyCollection<string> externalKeys,
        CancellationToken cancellationToken = default)
    {
        if (externalKeys.Count == 0)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        List<string> found = await _dbContext.ReflexQuestions
            .AsNoTracking()
            .Where(r => r.ExternalKey != null && externalKeys.Contains(r.ExternalKey))
            .Select(static r => r.ExternalKey!)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new HashSet<string>(found, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<IReadOnlyDictionary<string, ReflexQuestion>> GetByExternalKeysAsync(
        IReadOnlyCollection<string> externalKeys,
        CancellationToken cancellationToken = default)
    {
        if (externalKeys.Count == 0)
        {
            return new Dictionary<string, ReflexQuestion>(StringComparer.OrdinalIgnoreCase);
        }

        List<ReflexQuestion> found = await _dbContext.ReflexQuestions
            .Where(r => r.ExternalKey != null && externalKeys.Contains(r.ExternalKey))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var map = new Dictionary<string, ReflexQuestion>(StringComparer.OrdinalIgnoreCase);
        foreach (ReflexQuestion q in found)
        {
            if (!string.IsNullOrWhiteSpace(q.ExternalKey) && !map.ContainsKey(q.ExternalKey))
            {
                map[q.ExternalKey] = q;
            }
        }

        return map;
    }

    public async Task<bool> ExistsDuplicateAsync(
        string sentenceTemplate,
        string baseVerb,
        string signalTag,
        Guid? excludeId = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<ReflexQuestion> query = _dbContext.ReflexQuestions.AsNoTracking();
        if (excludeId.HasValue)
        {
            Guid id = excludeId.Value;
            query = query.Where(r => r.Id != id);
        }

        return await query.AnyAsync(
            r => EF.Functions.ILike(r.SentenceTemplate, sentenceTemplate) &&
                 EF.Functions.ILike(r.BaseVerb, baseVerb) &&
                 EF.Functions.ILike(r.SignalTag, signalTag),
            cancellationToken).ConfigureAwait(false);
    }

    public async Task AddAsync(ReflexQuestion question, CancellationToken cancellationToken = default)
    {
        await _dbContext.ReflexQuestions.AddAsync(question, cancellationToken).ConfigureAwait(false);
    }

    public async Task AddRangeAsync(IEnumerable<ReflexQuestion> questions, CancellationToken cancellationToken = default)
    {
        await _dbContext.ReflexQuestions.AddRangeAsync(questions, cancellationToken).ConfigureAwait(false);
    }

    public void Remove(ReflexQuestion question)
    {
        _dbContext.ReflexQuestions.Remove(question);
    }
}
