using Microsoft.Extensions.Caching.Memory;

namespace Errify.Web.Services.Auth;

/// <summary>
/// Ephemeral server-side memory bridge passing HttpOnly auth cookie tokens
/// from the HTTP/WebSocket handshake context into Blazor's InteractiveServer circuit
/// via IHostEnvironmentAuthenticationStateProvider, without touching browser storage.
/// </summary>
public sealed class ServerSideCookieBridge : IDisposable
{
    public const string BridgeIdClaimType = "errify_cookie_bridge_id";
    private const int MaxTokenLength = 8192;
    private static readonly TimeSpan EntryLifetime = TimeSpan.FromMinutes(5);

    private readonly IMemoryCache _cache;
    private readonly bool _ownsCache;

    public ServerSideCookieBridge()
    {
        _cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 10_000 });
        _ownsCache = true;
    }

    public ServerSideCookieBridge(IMemoryCache cache)
    {
        _cache = cache;
        _ownsCache = false;
    }

    public string Store(string? accessToken, string? refreshToken)
    {
        string? safeAccess = accessToken is { Length: <= MaxTokenLength } ? accessToken : null;
        string? safeRefresh = refreshToken is { Length: <= MaxTokenLength } ? refreshToken : null;

        string bridgeId = Guid.NewGuid().ToString("N");
        var options = new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = EntryLifetime,
            Size = 1
        };

        _cache.Set(
            BuildCacheKey(bridgeId),
            new BridgedTokens(safeAccess, safeRefresh),
            options);
        return bridgeId;
    }

    public void Dispose()
    {
        if (_ownsCache)
        {
            _cache.Dispose();
        }
    }

    public bool TryGet(string? bridgeId, out string? accessToken, out string? refreshToken)
    {
        accessToken = null;
        refreshToken = null;

        if (string.IsNullOrWhiteSpace(bridgeId))
        {
            return false;
        }

        if (_cache.TryGetValue(BuildCacheKey(bridgeId), out BridgedTokens? tokens) && tokens is not null)
        {
            accessToken = tokens.AccessToken;
            refreshToken = tokens.RefreshToken;
            return !string.IsNullOrWhiteSpace(accessToken) || !string.IsNullOrWhiteSpace(refreshToken);
        }

        return false;
    }

    private static string BuildCacheKey(string bridgeId) => $"errify:cookie-bridge:{bridgeId}";

    private sealed record BridgedTokens(string? AccessToken, string? RefreshToken);
}
