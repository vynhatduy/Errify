using Errify.Gamification.Application.Abstractions;
using Errify.Gamification.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Errify.Gamification.Infrastructure.Persistence;

public sealed class CardRepository : ICardRepository
{
    private readonly GamificationDbContext _dbContext;

    public CardRepository(GamificationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<CardDefinition>> GetAllDefinitionsAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.CardDefinitions
            .OrderBy(static c => c.Category)
            .ThenBy(static c => c.Rarity)
            .ThenBy(static c => c.UnlockThreshold)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<UserCard>> GetUserCardsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.UserCards
            .Where(c => c.UserId == userId)
            .OrderByDescending(static c => c.AwardedAtUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public Task AddDefinitionsAsync(IEnumerable<CardDefinition> definitions, CancellationToken cancellationToken = default)
    {
        return _dbContext.CardDefinitions.AddRangeAsync(definitions, cancellationToken);
    }

    public Task AddUserCardAsync(UserCard userCard, CancellationToken cancellationToken = default)
    {
        _dbContext.UserCards.Add(userCard);
        return Task.CompletedTask;
    }
}
