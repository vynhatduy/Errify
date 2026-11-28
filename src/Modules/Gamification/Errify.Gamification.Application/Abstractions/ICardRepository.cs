using Errify.Gamification.Domain.Entities;

namespace Errify.Gamification.Application.Abstractions;

public interface ICardRepository
{
    Task<IReadOnlyList<CardDefinition>> GetAllDefinitionsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UserCard>> GetUserCardsAsync(Guid userId, CancellationToken cancellationToken = default);

    Task AddDefinitionsAsync(IEnumerable<CardDefinition> definitions, CancellationToken cancellationToken = default);

    Task AddUserCardAsync(UserCard userCard, CancellationToken cancellationToken = default);
}
