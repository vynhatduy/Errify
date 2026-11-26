using Errify.AdaptiveLearning.Domain.Entities;

namespace Errify.AdaptiveLearning.Application.Abstractions;

public interface IDailyReviewQueueRepository
{
    Task<DailyReviewQueue?> GetByUserAndDateAsync(
        Guid userId,
        DateOnly date,
        CancellationToken cancellationToken = default);

    Task AddAsync(DailyReviewQueue queue, CancellationToken cancellationToken = default);
}
