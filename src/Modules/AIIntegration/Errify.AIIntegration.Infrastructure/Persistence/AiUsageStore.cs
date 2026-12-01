using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Models;
using Errify.AIIntegration.Domain;
using Errify.AIIntegration.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Errify.AIIntegration.Infrastructure.Persistence;

public sealed class AiUsageStore : IAiUsageStore
{
    private readonly AiIntegrationDbContext _db;

    public AiUsageStore(AiIntegrationDbContext db)
    {
        _db = db;
    }

    public Task<AiUsagePolicy?> GetPolicyAsync(CancellationToken cancellationToken = default)
    {
        return _db.AiUsagePolicies
            .SingleOrDefaultAsync(x => x.Id == AiUsagePolicy.DefaultId, cancellationToken);
    }

    public async Task UpsertPolicyAsync(AiUsagePolicy policy, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(policy);

        if (_db.Entry(policy).State == EntityState.Detached)
        {
            bool exists = await _db.AiUsagePolicies
                .AsNoTracking()
                .AnyAsync(x => x.Id == policy.Id, cancellationToken)
                .ConfigureAwait(false);

            if (exists)
            {
                _db.AiUsagePolicies.Update(policy);
            }
            else
            {
                _db.AiUsagePolicies.Add(policy);
            }
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task AddLogAsync(AiUsageLog log, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(log);
        _db.AiUsageLogs.Add(log);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<AiCallWindowCount> CountCallsAsync(
        Guid userId,
        AiFeature feature,
        DateTimeOffset sinceUtc,
        CancellationToken cancellationToken = default)
    {
        IQueryable<AiUsageLog> query = _db.AiUsageLogs
            .AsNoTracking()
            .Where(x => x.UserId == userId && x.Feature == feature && x.CreatedAtUtc >= sinceUtc);

        int count = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        if (count == 0)
        {
            return new AiCallWindowCount(0, null);
        }

        DateTimeOffset oldest = await query.MinAsync(x => x.CreatedAtUtc, cancellationToken).ConfigureAwait(false);
        return new AiCallWindowCount(count, oldest);
    }

    public async Task<decimal> SumCostAsync(DateTimeOffset fromUtc, CancellationToken cancellationToken = default)
    {
        decimal? sum = await _db.AiUsageLogs
            .AsNoTracking()
            .Where(x => x.CreatedAtUtc >= fromUtc)
            .SumAsync(x => (decimal?)x.CostUsd, cancellationToken)
            .ConfigureAwait(false);

        return sum ?? 0m;
    }

    public async Task<AiUsageAggregate> GetAggregateAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        int topUsers,
        CancellationToken cancellationToken = default)
    {
        IQueryable<AiUsageLog> query = _db.AiUsageLogs
            .AsNoTracking()
            .Where(x => x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc <= toUtc);

        var byFeatureRaw = await query
            .GroupBy(x => x.Feature)
            .Select(g => new
            {
                Feature = g.Key,
                Calls = g.LongCount(),
                Input = g.Sum(x => x.InputTokens),
                Output = g.Sum(x => x.OutputTokens),
                Cost = g.Sum(x => x.CostUsd)
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        List<AiFeatureUsageDto> byFeature = byFeatureRaw
            .OrderBy(static x => x.Feature)
            .Select(static x => new AiFeatureUsageDto(x.Feature.ToString(), x.Calls, x.Input, x.Output, x.Cost))
            .ToList();

        var topRaw = await query
            .GroupBy(x => x.UserId)
            .Select(g => new { UserId = g.Key, Calls = g.LongCount(), Cost = g.Sum(x => x.CostUsd) })
            .OrderByDescending(x => x.Cost)
            .ThenByDescending(x => x.Calls)
            .Take(Math.Max(1, topUsers))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        List<AiUserUsageDto> top = topRaw
            .Select(static x => new AiUserUsageDto(x.UserId, null, x.Calls, x.Cost))
            .ToList();

        return new AiUsageAggregate(byFeature, top);
    }

    public Task<AiUserLimitOverride?> GetOverrideAsync(
        Guid userId,
        AiFeature feature,
        CancellationToken cancellationToken = default)
    {
        return _db.AiUserLimitOverrides
            .SingleOrDefaultAsync(x => x.UserId == userId && x.Feature == feature, cancellationToken);
    }

    public async Task<IReadOnlyList<AiUserLimitOverride>> ListOverridesAsync(CancellationToken cancellationToken = default)
    {
        return await _db.AiUserLimitOverrides
            .AsNoTracking()
            .OrderBy(x => x.UserId)
            .ThenBy(x => x.Feature)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task UpsertOverrideAsync(AiUserLimitOverride limitOverride, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(limitOverride);

        if (_db.Entry(limitOverride).State == EntityState.Detached)
        {
            _db.AiUserLimitOverrides.Add(limitOverride);
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> RemoveOverrideAsync(
        Guid userId,
        AiFeature feature,
        CancellationToken cancellationToken = default)
    {
        int removed = await _db.AiUserLimitOverrides
            .Where(x => x.UserId == userId && x.Feature == feature)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        return removed > 0;
    }
}
