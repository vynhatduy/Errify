using Errify.Learning.Application.Abstractions;
using Errify.Learning.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Errify.Learning.Infrastructure.Persistence;

public sealed class LearningSessionRepository : ILearningSessionRepository
{
    private readonly LearningDbContext _dbContext;

    public LearningSessionRepository(LearningDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(LearningSession session, CancellationToken cancellationToken = default)
    {
        await _dbContext.LearningSessions.AddAsync(session, cancellationToken).ConfigureAwait(false);
    }

    public Task<LearningSession?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return _dbContext.LearningSessions
            .Include(static s => s.Questions)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
    }

    public Task<LearningSession?> GetByIdReadOnlyAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return _dbContext.LearningSessions
            .AsNoTracking()
            .Include(static s => s.Questions)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
    }
}
