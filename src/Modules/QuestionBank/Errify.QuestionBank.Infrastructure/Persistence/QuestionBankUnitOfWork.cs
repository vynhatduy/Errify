using Errify.QuestionBank.Application.Abstractions;
using Microsoft.EntityFrameworkCore.Storage;

namespace Errify.QuestionBank.Infrastructure.Persistence;

public sealed class QuestionBankUnitOfWork : IQuestionBankUnitOfWork
{
    private readonly QuestionBankDbContext _dbContext;

    public QuestionBankUnitOfWork(QuestionBankDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction is not null)
        {
            return await action(cancellationToken).ConfigureAwait(false);
        }

        await using IDbContextTransaction transaction = await _dbContext.Database
            .BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);

        try
        {
            TResult result = await action(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    public void ClearTracker()
    {
        _dbContext.ChangeTracker.Clear();
    }
}
