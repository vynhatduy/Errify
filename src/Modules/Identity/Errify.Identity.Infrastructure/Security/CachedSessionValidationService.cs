using Errify.Identity.Application.Abstractions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;

namespace Errify.Identity.Infrastructure.Security;

public sealed class CachedSessionValidationService : ISessionValidationService
{
    private static readonly TimeSpan ActiveCacheDuration = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan RevokedCacheDuration = TimeSpan.FromMinutes(15);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IMemoryCache _cache;
    private readonly TimeProvider _timeProvider;

    public CachedSessionValidationService(
        IServiceScopeFactory scopeFactory,
        IMemoryCache cache,
        TimeProvider timeProvider)
    {
        _scopeFactory = scopeFactory;
        _cache = cache;
        _timeProvider = timeProvider;
    }

    public async Task<bool> IsSessionActiveAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        if (sessionId == Guid.Empty)
        {
            return false;
        }

        string cacheKey = BuildKey(sessionId);
        if (_cache.TryGetValue(cacheKey, out bool cachedActive))
        {
            return cachedActive;
        }

        await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
        IIdentityRepository repository = scope.ServiceProvider.GetRequiredService<IIdentityRepository>();
        bool isActive = await repository
            .IsUserSessionActiveAsync(sessionId, _timeProvider.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);

        _cache.Set(cacheKey, isActive, isActive ? ActiveCacheDuration : RevokedCacheDuration);
        return isActive;
    }

    public void InvalidateSession(Guid sessionId)
    {
        if (sessionId == Guid.Empty)
        {
            return;
        }

        _cache.Set(BuildKey(sessionId), false, RevokedCacheDuration);
    }

    public void InvalidateSessions(IEnumerable<Guid> sessionIds)
    {
        if (sessionIds is null)
        {
            return;
        }

        foreach (Guid sessionId in sessionIds)
        {
            InvalidateSession(sessionId);
        }
    }

    private static string BuildKey(Guid sessionId) => $"identity:session:active:{sessionId:N}";
}
