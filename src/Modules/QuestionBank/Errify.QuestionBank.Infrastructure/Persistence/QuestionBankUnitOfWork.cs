using Errify.QuestionBank.Application.Abstractions;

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
}
