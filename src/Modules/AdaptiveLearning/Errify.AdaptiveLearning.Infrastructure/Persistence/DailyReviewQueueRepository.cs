using Errify.AdaptiveLearning.Application.Abstractions;
using Errify.AdaptiveLearning.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Errify.AdaptiveLearning.Infrastructure.Persistence;

public sealed class DailyReviewQueueRepository : IDailyReviewQueueRepository
{
    private readonly AdaptiveLearningDbContext _dbContext;

    public DailyReviewQueueRepository(AdaptiveLearningDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<DailyReviewQueue?> GetByUserAndDateAsync(
        Guid userId,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.DailyReviewQueues
            .Include(static q => q.Items)
            .FirstOrDefaultAsync(q => q.UserId == userId && q.Date == date, cancellationToken);
    }

    public async Task AddAsync(DailyReviewQueue queue, CancellationToken cancellationToken = default)
    {
        await _dbContext.DailyReviewQueues.AddAsync(queue, cancellationToken).ConfigureAwait(false);
    }
}
