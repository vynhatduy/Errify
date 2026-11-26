using Errify.Gamification.Application.Abstractions;
using Errify.SharedKernel.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Errify.Gamification.Infrastructure.Persistence;

public sealed class GamificationUnitOfWork : IGamificationUnitOfWork
{
    private readonly GamificationDbContext _dbContext;

    public GamificationUnitOfWork(GamificationDbContext dbContext)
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
                "A concurrency conflict occurred while saving gamification profile changes.",
                ex);
        }
    }
}
