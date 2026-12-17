using Errify.AdaptiveLearning.Domain.Entities;

namespace Errify.AdaptiveLearning.Application.Abstractions;

public interface IDailyReviewQueueRepository
{
    Task<DailyReviewQueue?> GetByUserAndDateAsync(
        Guid userId,
        DateOnly date,
        CancellationToken cancellationToken = default);

    Task<DailyReviewQueue?> GetByIdForUserAsync(
        Guid queueId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<DailyReviewQueue?>(null);

    Task AddAsync(DailyReviewQueue queue, CancellationToken cancellationToken = default);

    void Remove(DailyReviewQueue queue) { }
}
