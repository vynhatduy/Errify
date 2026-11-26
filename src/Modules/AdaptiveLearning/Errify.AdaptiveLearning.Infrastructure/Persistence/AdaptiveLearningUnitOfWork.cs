using Errify.AdaptiveLearning.Application.Abstractions;
using Errify.SharedKernel.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Errify.AdaptiveLearning.Infrastructure.Persistence;

public sealed class AdaptiveLearningUnitOfWork : IAdaptiveLearningUnitOfWork
{
    private readonly AdaptiveLearningDbContext _dbContext;

    public AdaptiveLearningUnitOfWork(AdaptiveLearningDbContext dbContext)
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
                "A concurrency conflict occurred while saving daily review queue changes.",
                ex);
        }
    }
}
