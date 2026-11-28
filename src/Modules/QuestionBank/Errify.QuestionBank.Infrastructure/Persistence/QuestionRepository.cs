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
        QuestionApprovalStatus? approvalStatus = null,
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
                || (q.ContributedByName != null && q.ContributedByName.ToLower().Contains(pattern))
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

        if (approvalStatus.HasValue)
        {
            QuestionApprovalStatus statusValue = approvalStatus.Value;
            filtered = filtered.Where(q => q.ApprovalStatus == statusValue);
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
            "status" => ascending
                ? filtered.OrderBy(static q => q.ApprovalStatus).ThenByDescending(static q => q.UpdatedAtUtc)
                : filtered.OrderByDescending(static q => q.ApprovalStatus).ThenByDescending(static q => q.UpdatedAtUtc),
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

    public async Task<IReadOnlyList<Question>> ListByContributorAsync(
        Guid contributorUserId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Questions
            .AsNoTracking()
            .Where(q => q.ContributedByUserId == contributorUserId)
            .OrderByDescending(static q => q.CreatedAtUtc)
            .ThenBy(static q => q.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<ContributorLeaderboardDto> GetContributorLeaderboardAsync(
        int top = 50,
        CancellationToken cancellationToken = default)
    {
        var rawContributions = await _dbContext.Questions
            .AsNoTracking()
            .Where(static q => q.ContributedByUserId != null)
            .Select(static q => new
            {
                UserId = q.ContributedByUserId!.Value,
                Name = q.ContributedByName,
                q.ApprovalStatus,
                q.CreatedAtUtc
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var grouped = rawContributions
            .GroupBy(static x => x.UserId)
            .Select(g =>
            {
                int approvedCount = g.Count(static x => x.ApprovalStatus == QuestionApprovalStatus.Approved);
                int totalSubmitted = g.Count();
                DateTimeOffset latest = g.Max(static x => x.CreatedAtUtc);
                string displayName = g
                    .OrderByDescending(static x => x.CreatedAtUtc)
                    .Select(static x => x.Name)
                    .FirstOrDefault(static n => !string.IsNullOrWhiteSpace(n)) ?? "Thành viên Errify";

                return new
                {
                    UserId = g.Key,
                    ContributorName = displayName,
                    ApprovedCount = approvedCount,
                    TotalSubmittedCount = totalSubmitted,
                    LatestContributedAtUtc = latest
                };
            })
            .Where(static x => x.ApprovedCount > 0)
            .OrderByDescending(static x => x.ApprovedCount)
            .ThenByDescending(static x => x.TotalSubmittedCount)
            .ThenBy(static x => x.LatestContributedAtUtc)
            .ToList();

        int totalApproved = grouped.Sum(static x => x.ApprovedCount);
        int totalContributors = grouped.Count;

        List<ContributorLeaderboardEntryDto> entries = grouped
            .Take(top)
            .Select((item, index) => new ContributorLeaderboardEntryDto(
                index + 1,
                item.UserId,
                item.ContributorName,
                item.ApprovedCount,
                item.TotalSubmittedCount,
                item.LatestContributedAtUtc))
            .ToList();

        return new ContributorLeaderboardDto(totalApproved, totalContributors, entries);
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

        int pendingApprovalCount = await _dbContext.Questions
            .AsNoTracking()
            .CountAsync(static q => q.ApprovalStatus == QuestionApprovalStatus.PendingApproval, cancellationToken)
            .ConfigureAwait(false);

        int manualCount = sourceCounts.FirstOrDefault(static x => x.Source == QuestionSource.Manual)?.Count ?? 0;
        int jsonImportCount = sourceCounts.FirstOrDefault(static x => x.Source == QuestionSource.JsonImport)?.Count ?? 0;
        int aiGeneratedCount = sourceCounts.FirstOrDefault(static x => x.Source == QuestionSource.AiGenerated)?.Count ?? 0;
        int userContributedCount = sourceCounts.FirstOrDefault(static x => x.Source == QuestionSource.UserContributed)?.Count ?? 0;
        int sampleSeedCount = sourceCounts.FirstOrDefault(static x => x.Source == QuestionSource.SampleSeed)?.Count ?? 0;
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
            byLevel,
            userContributedCount,
            pendingApprovalCount,
            sampleSeedCount);
    }

    public async Task<HashSet<string>> GetExistingExternalKeysAsync(
        IReadOnlyCollection<string> externalKeys,
        CancellationToken cancellationToken = default)
    {
        if (externalKeys.Count == 0)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        var existing = new HashSet<string>(StringComparer.Ordinal);
        const int chunkSize = 1000;
        foreach (string[] chunk in externalKeys.Chunk(chunkSize))
        {
            List<string?> found = await _dbContext.Questions
                .AsNoTracking()
                .Where(q => q.ExternalKey != null && chunk.Contains(q.ExternalKey))
                .Select(static q => q.ExternalKey)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            foreach (string? key in found)
            {
                if (!string.IsNullOrWhiteSpace(key))
                {
                    existing.Add(key);
                }
            }
        }

        return existing;
    }
}
