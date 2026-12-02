using Errify.Dictation.Application.Abstractions;

namespace Errify.Dictation.Infrastructure.Persistence;

internal sealed class DictationUnitOfWork(DictationDbContext dbContext) : IDictationUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return dbContext.SaveChangesAsync(cancellationToken);
    }
}
