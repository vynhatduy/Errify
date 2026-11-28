using Microsoft.Extensions.Caching.Memory;

namespace Errify.Web.Services.Auth;

/// <summary>
/// Ephemeral server-side memory bridge passing HttpOnly auth cookie tokens
/// from the HTTP/WebSocket handshake context into Blazor's InteractiveServer circuit
/// via IHostEnvironmentAuthenticationStateProvider, without touching browser storage.
/// </summary>
public sealed class ServerSideCookieBridge
{
    public const string BridgeIdClaimType = "errify_cookie_bridge_id";
    private static readonly TimeSpan EntryLifetime = TimeSpan.FromMinutes(5);

    private readonly IMemoryCache _cache;

    public ServerSideCookieBridge(IMemoryCache cache)
    {
        _cache = cache;
    }

    public string Store(string? accessToken, string? refreshToken)
    {
        string bridgeId = Guid.NewGuid().ToString("N");
        _cache.Set(
            BuildCacheKey(bridgeId),
            new BridgedTokens(accessToken, refreshToken),
            EntryLifetime);
        return bridgeId;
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
