using Errify.Dictation.Domain.Entities;

namespace Errify.Dictation.Application.Abstractions;

public interface IDictationRepository
{
    Task AddPackAsync(DictationPack pack, CancellationToken cancellationToken = default);

    Task AddAttemptAsync(DictationAttempt attempt, CancellationToken cancellationToken = default);

    Task<DictationPack?> GetPackByIdAsync(Guid packId, CancellationToken cancellationToken = default);

    Task<DictationItem?> GetItemByIdAsync(Guid itemId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DictationPack>> ListPublishedPacksAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DictationPack>> ListAllPacksAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, (int? BestAccuracy, int AttemptCount)>> GetUserItemStatsAsync(
        Guid userId,
        IReadOnlyCollection<Guid> itemIds,
        CancellationToken cancellationToken = default);

    void RemovePack(DictationPack pack);
}
