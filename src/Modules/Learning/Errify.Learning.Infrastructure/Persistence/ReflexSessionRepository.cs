using Errify.Learning.Application.Abstractions;
using Errify.Learning.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Errify.Learning.Infrastructure.Persistence;

internal sealed class ReflexSessionRepository : IReflexSessionRepository
{
    private readonly LearningDbContext _dbContext;

    public ReflexSessionRepository(LearningDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task AddAsync(ReflexSession session, CancellationToken cancellationToken = default)
    {
        _dbContext.ReflexSessions.Add(session);
        return Task.CompletedTask;
    }

    public Task<ReflexSession?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return _dbContext.ReflexSessions
            .Include(static s => s.Items)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
    }
}
