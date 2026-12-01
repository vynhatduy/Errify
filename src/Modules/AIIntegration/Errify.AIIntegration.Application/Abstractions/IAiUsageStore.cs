using Errify.AIIntegration.Application.Models;
using Errify.AIIntegration.Domain;
using Errify.AIIntegration.Domain.Entities;

namespace Errify.AIIntegration.Application.Abstractions;

public interface IAiUsageStore
{
    Task<AiUsagePolicy?> GetPolicyAsync(CancellationToken cancellationToken = default);

    Task UpsertPolicyAsync(AiUsagePolicy policy, CancellationToken cancellationToken = default);

    Task AddLogAsync(AiUsageLog log, CancellationToken cancellationToken = default);

    Task<AiCallWindowCount> CountCallsAsync(
        Guid userId,
        AiFeature feature,
        DateTimeOffset sinceUtc,
        CancellationToken cancellationToken = default);

    Task<decimal> SumCostAsync(DateTimeOffset fromUtc, CancellationToken cancellationToken = default);

    Task<AiUsageAggregate> GetAggregateAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        int topUsers,
        CancellationToken cancellationToken = default);

    Task<AiUserLimitOverride?> GetOverrideAsync(
        Guid userId,
        AiFeature feature,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AiUserLimitOverride>> ListOverridesAsync(CancellationToken cancellationToken = default);

    Task UpsertOverrideAsync(AiUserLimitOverride limitOverride, CancellationToken cancellationToken = default);

    Task<bool> RemoveOverrideAsync(Guid userId, AiFeature feature, CancellationToken cancellationToken = default);
}

public sealed record AiCallWindowCount(int Count, DateTimeOffset? OldestUtc);
