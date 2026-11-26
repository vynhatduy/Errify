using Errify.Notifications.Application.Abstractions;
using Errify.SharedKernel.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Errify.Notifications.Infrastructure.Persistence;

public sealed class NotificationUnitOfWork : INotificationUnitOfWork
{
    private readonly NotificationDbContext _dbContext;

    public NotificationUnitOfWork(NotificationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyConflictException(
                "A concurrency conflict occurred while saving notification changes.",
                ex);
        }
    }
}
