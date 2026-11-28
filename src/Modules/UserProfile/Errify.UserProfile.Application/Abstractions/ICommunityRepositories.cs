using Errify.UserProfile.Application.Models;
using Errify.UserProfile.Domain.Entities;
using Errify.UserProfile.Domain.Enums;

namespace Errify.UserProfile.Application.Abstractions;

public interface IDonationRecordRepository
{
    Task<DonationRecord?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<DonationRecord?> GetByNormalizedKeyAsync(string normalizedDonorKey, CancellationToken cancellationToken = default);

    Task AddAsync(DonationRecord record, CancellationToken cancellationToken = default);

    void Remove(DonationRecord record);

    Task<DonationLeaderboardDto> GetLeaderboardAsync(int top = 50, CancellationToken cancellationToken = default);

    Task<AdminDonationRecordsPageDto> SearchPagedAsync(
        string? search,
        string? sortBy,
        string? sortDir,
        int skip,
        int take,
        CancellationToken cancellationToken = default);
}

public interface IUserFeedbackRepository
{
    Task<UserFeedback?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task AddAsync(UserFeedback feedback, CancellationToken cancellationToken = default);

    void Remove(UserFeedback feedback);

    Task<IReadOnlyList<UserFeedback>> ListByUserAsync(
        Guid userId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<AdminFeedbacksPageDto> SearchPagedAsync(
        string? search,
        FeedbackCategory? category,
        FeedbackStatus? status,
        string? sortBy,
        string? sortDir,
        int skip,
        int take,
        CancellationToken cancellationToken = default);
}
