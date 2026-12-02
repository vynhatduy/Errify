using Errify.Dictation.Application.Abstractions;
using Errify.Dictation.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Errify.Dictation.Infrastructure.Persistence;

internal sealed class DictationRepository(DictationDbContext dbContext) : IDictationRepository
{
    public async Task AddPackAsync(DictationPack pack, CancellationToken cancellationToken = default)
    {
        await dbContext.Packs.AddAsync(pack, cancellationToken);
    }

    public async Task AddAttemptAsync(DictationAttempt attempt, CancellationToken cancellationToken = default)
    {
        await dbContext.Attempts.AddAsync(attempt, cancellationToken);
    }

    public async Task<DictationPack?> GetPackByIdAsync(Guid packId, CancellationToken cancellationToken = default)
    {
        return await dbContext.Packs
            .Include(static p => p.Items)
            .FirstOrDefaultAsync(p => p.Id == packId, cancellationToken);
    }

    public async Task<DictationItem?> GetItemByIdAsync(Guid itemId, CancellationToken cancellationToken = default)
    {
        return await dbContext.Items
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == itemId, cancellationToken);
    }

    public async Task<IReadOnlyList<DictationPack>> ListPublishedPacksAsync(CancellationToken cancellationToken = default)
    {
        return await dbContext.Packs
            .AsNoTracking()
            .Include(static p => p.Items)
            .Where(static p => p.IsPublished)
            .OrderByDescending(static p => p.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DictationPack>> ListAllPacksAsync(CancellationToken cancellationToken = default)
    {
        return await dbContext.Packs
            .AsNoTracking()
            .Include(static p => p.Items)
            .OrderByDescending(static p => p.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, (int? BestAccuracy, int AttemptCount)>> GetUserItemStatsAsync(
        Guid userId,
        IReadOnlyCollection<Guid> itemIds,
        CancellationToken cancellationToken = default)
    {
        if (itemIds.Count == 0)
        {
            return new Dictionary<Guid, (int? BestAccuracy, int AttemptCount)>();
        }

        var rows = await dbContext.Attempts
            .AsNoTracking()
            .Where(a => a.UserId == userId && itemIds.Contains(a.DictationItemId))
            .GroupBy(static a => a.DictationItemId)
            .Select(static g => new
            {
                ItemId = g.Key,
                BestAccuracy = g.Max(static x => x.AccuracyPercent),
                AttemptCount = g.Count()
            })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(
            static r => r.ItemId,
            static r => ((int?)r.BestAccuracy, r.AttemptCount));
    }

    public void RemovePack(DictationPack pack)
    {
        dbContext.Packs.Remove(pack);
    }
}
