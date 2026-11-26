using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Errify.QuestionBank.Infrastructure.Persistence;

public sealed class QuestionRepository : IQuestionRepository
{
    private readonly QuestionBankDbContext _dbContext;

    public QuestionRepository(QuestionBankDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(Question question, CancellationToken cancellationToken = default)
    {
        await _dbContext.Questions.AddAsync(question, cancellationToken).ConfigureAwait(false);
    }

    public async Task AddRangeAsync(IReadOnlyCollection<Question> questions, CancellationToken cancellationToken = default)
    {
        await _dbContext.Questions.AddRangeAsync(questions, cancellationToken).ConfigureAwait(false);
    }

    public Task<Question?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return _dbContext.Questions
            .FirstOrDefaultAsync(q => q.Id == id, cancellationToken);
    }

    public Task<Question?> GetByExternalKeyAsync(string externalKey, CancellationToken cancellationToken = default)
    {
        return _dbContext.Questions
            .FirstOrDefaultAsync(q => q.ExternalKey == externalKey, cancellationToken);
    }

    public async Task<IReadOnlyList<Question>> ListAsync(
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Questions
            .AsNoTracking()
            .OrderByDescending(static q => q.CreatedAtUtc)
            .ThenBy(static q => q.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
