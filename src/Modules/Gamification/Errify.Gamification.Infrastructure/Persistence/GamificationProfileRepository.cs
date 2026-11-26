using Errify.Gamification.Application.Abstractions;
using Errify.Gamification.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Errify.Gamification.Infrastructure.Persistence;

public sealed class GamificationProfileRepository : IGamificationProfileRepository
{
    private readonly GamificationDbContext _dbContext;

    public GamificationProfileRepository(GamificationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<GamificationProfile?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return _dbContext.GamificationProfiles
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
    }

    public Task<GamificationProfile?> FindByUserIdReadOnlyAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return _dbContext.GamificationProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
    }

    public async Task AddAsync(GamificationProfile profile, CancellationToken cancellationToken = default)
    {
        await _dbContext.GamificationProfiles.AddAsync(profile, cancellationToken).ConfigureAwait(false);
    }
}
