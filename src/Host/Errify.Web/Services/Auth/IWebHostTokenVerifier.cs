using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Errify.Web.Models;
using Microsoft.Extensions.Caching.Memory;

namespace Errify.Web.Services.Auth;

public sealed record VerifiedHostUser(
    Guid UserId,
    string Email,
    string Role);

public interface IWebHostTokenVerifier
{
    Task<VerifiedHostUser?> VerifyAccessTokenAsync(
        string accessToken,
        string? refreshToken,
        CancellationToken cancellationToken = default);
}

public sealed class BackendWebHostTokenVerifier : IWebHostTokenVerifier, IDisposable
{
    private const int MaxCookieValueLength = 8192;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly MemoryCache _cache = new(new MemoryCacheOptions { SizeLimit = 10_000 });

    public BackendWebHostTokenVerifier(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory;
    }

    public async Task<VerifiedHostUser?> VerifyAccessTokenAsync(
        string accessToken,
        string? refreshToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(accessToken) || accessToken.Length > MaxCookieValueLength)
        {
            return null;
        }

        string cacheKey = BuildCacheKey(accessToken);
        if (_cache.TryGetValue(cacheKey, out VerifiedHostUser? cached))
        {
            return cached;
        }

        try
        {
            HttpClient client = _httpClientFactory.CreateClient(BffAuthEndpoints.BackendHttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
            string cookieHeader = string.IsNullOrWhiteSpace(refreshToken) || refreshToken.Length > MaxCookieValueLength
                ? $"{AuthCookieStore.AccessTokenCookieName}={accessToken}"
                : $"{AuthCookieStore.AccessTokenCookieName}={accessToken}; {AuthCookieStore.RefreshTokenCookieName}={refreshToken}";
            request.Headers.TryAddWithoutValidation("Cookie", cookieHeader);

            using HttpResponseMessage response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            AuthUserResponse? user = await response.Content
                .ReadFromJsonAsync<AuthUserResponse>(cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            if (user is null || user.UserId == Guid.Empty)
            {
                return null;
            }

            var verified = new VerifiedHostUser(
                user.UserId,
                user.Email ?? string.Empty,
                string.IsNullOrWhiteSpace(user.Role) ? "Learner" : user.Role);

            _cache.Set(
                cacheKey,
                verified,
                new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = CacheDuration,
                    Size = 1
                });

            return verified;
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        _cache.Dispose();
    }

    private static string BuildCacheKey(string accessToken)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(accessToken));
        return $"errify:host-verify:{Convert.ToHexString(hash)}";
    }
}
