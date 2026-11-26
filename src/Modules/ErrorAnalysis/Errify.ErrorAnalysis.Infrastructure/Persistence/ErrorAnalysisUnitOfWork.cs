using Errify.ErrorAnalysis.Application.Abstractions;
using Errify.SharedKernel.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Errify.ErrorAnalysis.Infrastructure.Persistence;

public sealed class ErrorAnalysisUnitOfWork : IErrorAnalysisUnitOfWork
{
    private readonly ErrorAnalysisDbContext _dbContext;

    public ErrorAnalysisUnitOfWork(ErrorAnalysisDbContext dbContext)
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
                "A concurrency conflict occurred while saving error analysis records.",
                ex);
        }
    }
}
