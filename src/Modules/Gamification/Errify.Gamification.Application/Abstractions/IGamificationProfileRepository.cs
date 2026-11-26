using Errify.Gamification.Domain.Entities;

namespace Errify.Gamification.Application.Abstractions;

public interface IGamificationProfileRepository
{
    Task<GamificationProfile?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<GamificationProfile?> FindByUserIdReadOnlyAsync(Guid userId, CancellationToken cancellationToken = default);

    Task AddAsync(GamificationProfile profile, CancellationToken cancellationToken = default);
}
