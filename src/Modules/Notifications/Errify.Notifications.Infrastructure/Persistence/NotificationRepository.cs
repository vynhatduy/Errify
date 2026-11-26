using Errify.Notifications.Application.Abstractions;
using Errify.Notifications.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Errify.Notifications.Infrastructure.Persistence;

internal sealed class NotificationRepository : INotificationRepository
{
    private readonly NotificationDbContext _dbContext;

    public NotificationRepository(NotificationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(NotificationRecord record, CancellationToken cancellationToken = default)
    {
        await _dbContext.NotificationRecords.AddAsync(record, cancellationToken).ConfigureAwait(false);
    }

    public Task<NotificationRecord?> FindByIdForUserAsync(
        Guid notificationId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.NotificationRecords
            .SingleOrDefaultAsync(
                n => n.Id == notificationId && n.UserId == userId,
                cancellationToken);
    }

    public async Task<IReadOnlyList<NotificationRecord>> GetByUserIdAsync(
        Guid userId,
        int limit,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.NotificationRecords
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
