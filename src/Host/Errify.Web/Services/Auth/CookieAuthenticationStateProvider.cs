using System.Security.Claims;
using Errify.Web.Models;
using Errify.Web.Services.Api;
using Microsoft.AspNetCore.Components.Authorization;

namespace Errify.Web.Services.Auth;

public sealed class CookieAuthenticationStateProvider : AuthenticationStateProvider
{
    private static readonly ClaimsPrincipal AnonymousPrincipal = new(new ClaimsIdentity());

    private readonly IErrifyApiClient _apiClient;
    private readonly AuthCookieStore _cookieStore;
    private ClaimsPrincipal? _cachedPrincipal;
    private string? _knownEmail;

    public CookieAuthenticationStateProvider(
        IErrifyApiClient apiClient,
        AuthCookieStore cookieStore)
    {
        _apiClient = apiClient;
        _cookieStore = cookieStore;
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        if (_cachedPrincipal?.Identity?.IsAuthenticated == true)
        {
            return new AuthenticationState(_cachedPrincipal);
        }

        if (!_cookieStore.HasAnyAuthCookie)
        {
            return new AuthenticationState(AnonymousPrincipal);
        }

        ApiResult<UserProfileViewModel> profileResult = await _apiClient.GetMeAsync().ConfigureAwait(false);
        if (profileResult.IsSuccess && profileResult.Value is not null)
        {
            _cachedPrincipal = BuildPrincipal(profileResult.Value.UserId, _knownEmail);
            return new AuthenticationState(_cachedPrincipal);
        }

        if (profileResult.StatusCode == 401)
        {
            ApiResult<AuthUserResponse> refreshResult = await _apiClient.RefreshAsync().ConfigureAwait(false);
            if (refreshResult.IsSuccess && refreshResult.Value is not null)
            {
                _knownEmail = refreshResult.Value.Email;
                ApiResult<UserProfileViewModel> retriedProfile = await _apiClient.GetMeAsync().ConfigureAwait(false);
                if (retriedProfile.IsSuccess && retriedProfile.Value is not null)
                {
                    _cachedPrincipal = BuildPrincipal(retriedProfile.Value.UserId, _knownEmail);
                    return new AuthenticationState(_cachedPrincipal);
                }
            }
        }

        _cachedPrincipal = AnonymousPrincipal;
        return new AuthenticationState(AnonymousPrincipal);
    }

    public void NotifyUserAuthenticated(Guid userId, string email)
    {
        _knownEmail = email;
        _cachedPrincipal = BuildPrincipal(userId, email);
        NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(_cachedPrincipal)));
    }

    public void NotifyUserLoggedOut()
    {
        _knownEmail = null;
        _cachedPrincipal = AnonymousPrincipal;
        _cookieStore.Clear();
        NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(AnonymousPrincipal)));
    }

    private static ClaimsPrincipal BuildPrincipal(Guid userId, string? email)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new("sub", userId.ToString())
        };

        if (!string.IsNullOrWhiteSpace(email))
        {
            claims.Add(new Claim(ClaimTypes.Name, email));
            claims.Add(new Claim(ClaimTypes.Email, email));
        }
        else
        {
            claims.Add(new Claim(ClaimTypes.Name, "Học viên Errify"));
        }

        var identity = new ClaimsIdentity(claims, authenticationType: "ErrifyHttpOnlyCookie");
        return new ClaimsPrincipal(identity);
    }
}
