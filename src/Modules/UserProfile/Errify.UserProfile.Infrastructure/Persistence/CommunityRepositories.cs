using Errify.UserProfile.Application.Abstractions;
using Errify.UserProfile.Application.Models;
using Errify.UserProfile.Domain.Entities;
using Errify.UserProfile.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Errify.UserProfile.Infrastructure.Persistence;

public sealed class DonationRecordRepository : IDonationRecordRepository
{
    private readonly UserProfileDbContext _dbContext;

    public DonationRecordRepository(UserProfileDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<DonationRecord?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return _dbContext.DonationRecords.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public Task<DonationRecord?> GetByNormalizedKeyAsync(
        string normalizedDonorKey,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.DonationRecords
            .FirstOrDefaultAsync(x => x.NormalizedDonorKey == normalizedDonorKey, cancellationToken);
    }

    public async Task AddAsync(DonationRecord record, CancellationToken cancellationToken = default)
    {
        await _dbContext.DonationRecords.AddAsync(record, cancellationToken).ConfigureAwait(false);
    }

    public void Remove(DonationRecord record)
    {
        _dbContext.DonationRecords.Remove(record);
    }

    public async Task<DonationLeaderboardDto> GetLeaderboardAsync(
        int top = 50,
        CancellationToken cancellationToken = default)
    {
        int clampedTop = Math.Clamp(top, 1, 100);
        IQueryable<DonationRecord> query = _dbContext.DonationRecords.AsNoTracking();

        int totalDonors = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        long totalAmount = totalDonors == 0
            ? 0L
            : await query.SumAsync(static x => x.TotalAmountVnd, cancellationToken).ConfigureAwait(false);
        int totalDonations = totalDonors == 0
            ? 0
            : await query.SumAsync(static x => x.DonationCount, cancellationToken).ConfigureAwait(false);

        List<DonationRecord> topRecords = await query
            .OrderByDescending(static x => x.TotalAmountVnd)
            .ThenByDescending(static x => x.DonationCount)
            .ThenByDescending(static x => x.LastDonatedAtUtc)
            .Take(clampedTop)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        List<DonationLeaderboardEntryDto> entries = topRecords
            .Select((item, index) => new DonationLeaderboardEntryDto(
                index + 1,
                item.Id,
                item.DonorName,
                item.TotalAmountVnd,
                item.DonationCount,
                item.LastNote,
                item.LastDonatedAtUtc))
            .ToList();

        return new DonationLeaderboardDto(totalAmount, totalDonors, totalDonations, entries);
    }

    public async Task<AdminDonationRecordsPageDto> SearchPagedAsync(
        string? search,
        string? sortBy,
        string? sortDir,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        IQueryable<DonationRecord> baseQuery = _dbContext.DonationRecords.AsNoTracking();
        int totalCount = await baseQuery.CountAsync(cancellationToken).ConfigureAwait(false);
        long totalAmount = totalCount > 0
            ? await baseQuery.SumAsync(static x => x.TotalAmountVnd, cancellationToken).ConfigureAwait(false)
            : 0;

        IQueryable<DonationRecord> filtered = baseQuery;
        if (!string.IsNullOrWhiteSpace(search))
        {
            string pattern = search.Trim().ToLowerInvariant();
            filtered = filtered.Where(x =>
                x.DonorName.ToLower().Contains(pattern)
                || (x.LastNote != null && x.LastNote.ToLower().Contains(pattern)));
        }

        int filteredCount = await filtered.CountAsync(cancellationToken).ConfigureAwait(false);

        bool ascending = string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase);
        IOrderedQueryable<DonationRecord> ordered = (sortBy?.Trim().ToLowerInvariant()) switch
        {
            "name" => ascending
                ? filtered.OrderBy(static x => x.DonorName).ThenByDescending(static x => x.TotalAmountVnd)
                : filtered.OrderByDescending(static x => x.DonorName).ThenByDescending(static x => x.TotalAmountVnd),
            "count" => ascending
                ? filtered.OrderBy(static x => x.DonationCount).ThenByDescending(static x => x.TotalAmountVnd)
                : filtered.OrderByDescending(static x => x.DonationCount).ThenByDescending(static x => x.TotalAmountVnd),
            "lastdonated" => ascending
                ? filtered.OrderBy(static x => x.LastDonatedAtUtc).ThenByDescending(static x => x.TotalAmountVnd)
                : filtered.OrderByDescending(static x => x.LastDonatedAtUtc).ThenByDescending(static x => x.TotalAmountVnd),
            _ => ascending
                ? filtered.OrderBy(static x => x.TotalAmountVnd).ThenByDescending(static x => x.LastDonatedAtUtc)
                : filtered.OrderByDescending(static x => x.TotalAmountVnd).ThenByDescending(static x => x.LastDonatedAtUtc)
        };

        List<DonationRecordDto> items = await ordered
            .Skip(skip)
            .Take(take)
            .Select(static x => new DonationRecordDto(
                x.Id,
                x.DonorName,
                x.TotalAmountVnd,
                x.DonationCount,
                x.LastNote,
                x.LastDonatedAtUtc,
                x.CreatedAtUtc,
                x.UpdatedAtUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new AdminDonationRecordsPageDto(items, totalCount, filteredCount, totalAmount);
    }
}

public sealed class UserFeedbackRepository : IUserFeedbackRepository
{
    private readonly UserProfileDbContext _dbContext;

    public UserFeedbackRepository(UserProfileDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<UserFeedback?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return _dbContext.UserFeedbacks.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task AddAsync(UserFeedback feedback, CancellationToken cancellationToken = default)
    {
        await _dbContext.UserFeedbacks.AddAsync(feedback, cancellationToken).ConfigureAwait(false);
    }

    public void Remove(UserFeedback feedback)
    {
        _dbContext.UserFeedbacks.Remove(feedback);
    }

    public async Task<IReadOnlyList<UserFeedback>> ListByUserAsync(
        Guid userId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.UserFeedbacks
            .AsNoTracking()
            .Where(x => x.UserId == userId)
            .OrderByDescending(static x => x.CreatedAtUtc)
            .ThenBy(static x => x.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<AdminFeedbacksPageDto> SearchPagedAsync(
        string? search,
        FeedbackCategory? category,
        FeedbackStatus? status,
        string? sortBy,
        string? sortDir,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        IQueryable<UserFeedback> baseQuery = _dbContext.UserFeedbacks.AsNoTracking();

        var statusCounts = await baseQuery
            .GroupBy(static x => x.Status)
            .Select(static g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        int totalCount = statusCounts.Sum(static x => x.Count);
        int newCount = statusCounts.FirstOrDefault(static x => x.Status == FeedbackStatus.New)?.Count ?? 0;
        int inReviewCount = statusCounts.FirstOrDefault(static x => x.Status == FeedbackStatus.InReview)?.Count ?? 0;
        int resolvedCount = statusCounts.FirstOrDefault(static x => x.Status == FeedbackStatus.Resolved)?.Count ?? 0;

        IQueryable<UserFeedback> filtered = baseQuery;

        if (!string.IsNullOrWhiteSpace(search))
        {
            string pattern = search.Trim().ToLowerInvariant();
            filtered = filtered.Where(x =>
                x.Title.ToLower().Contains(pattern)
                || x.Content.ToLower().Contains(pattern)
                || x.UserDisplayName.ToLower().Contains(pattern)
                || x.UserEmail.ToLower().Contains(pattern)
                || (x.AdminReply != null && x.AdminReply.ToLower().Contains(pattern)));
        }

        if (category.HasValue)
        {
            FeedbackCategory categoryValue = category.Value;
            filtered = filtered.Where(x => x.Category == categoryValue);
        }

        if (status.HasValue)
        {
            FeedbackStatus statusValue = status.Value;
            filtered = filtered.Where(x => x.Status == statusValue);
        }

        int filteredCount = await filtered.CountAsync(cancellationToken).ConfigureAwait(false);

        bool ascending = string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase);
        IOrderedQueryable<UserFeedback> ordered = (sortBy?.Trim().ToLowerInvariant()) switch
        {
            "title" => ascending
                ? filtered.OrderBy(static x => x.Title).ThenByDescending(static x => x.CreatedAtUtc)
                : filtered.OrderByDescending(static x => x.Title).ThenByDescending(static x => x.CreatedAtUtc),
            "category" => ascending
                ? filtered.OrderBy(static x => x.Category).ThenByDescending(static x => x.CreatedAtUtc)
                : filtered.OrderByDescending(static x => x.Category).ThenByDescending(static x => x.CreatedAtUtc),
            "status" => ascending
                ? filtered.OrderBy(static x => x.Status).ThenByDescending(static x => x.CreatedAtUtc)
                : filtered.OrderByDescending(static x => x.Status).ThenByDescending(static x => x.CreatedAtUtc),
            "user" => ascending
                ? filtered.OrderBy(static x => x.UserDisplayName).ThenByDescending(static x => x.CreatedAtUtc)
                : filtered.OrderByDescending(static x => x.UserDisplayName).ThenByDescending(static x => x.CreatedAtUtc),
            _ => ascending
                ? filtered.OrderBy(static x => x.CreatedAtUtc).ThenBy(static x => x.Id)
                : filtered.OrderByDescending(static x => x.CreatedAtUtc).ThenBy(static x => x.Id)
        };

        List<UserFeedbackDto> items = await ordered
            .Skip(skip)
            .Take(take)
            .Select(static x => new UserFeedbackDto(
                x.Id,
                x.UserId,
                x.UserDisplayName,
                x.UserEmail,
                x.Category,
                x.Title,
                x.Content,
                x.Status,
                x.AdminReply,
                x.HandledByAdminId,
                x.HandledAtUtc,
                x.CreatedAtUtc,
                x.UpdatedAtUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new AdminFeedbacksPageDto(items, totalCount, filteredCount, newCount, inReviewCount, resolvedCount);
    }
}
