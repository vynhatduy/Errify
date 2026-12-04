using System.Security.Claims;
using Errify.Web.Models;
using Errify.Web.Services.Api;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;

namespace Errify.Web.Services.Auth;

public sealed class CookieAuthenticationStateProvider
    : AuthenticationStateProvider, IHostEnvironmentAuthenticationStateProvider
{
    public const string EmailVerifiedClaimType = "errify:email_verified";
    public const string RequiresEmailVerificationClaimType = "errify:requires_email_verification";

    private static readonly ClaimsPrincipal AnonymousPrincipal = new(new ClaimsIdentity());

    private readonly IErrifyApiClient _apiClient;
    private readonly AuthCookieStore _cookieStore;
    private readonly IHttpContextAccessor? _httpContextAccessor;
    private readonly ServerSideCookieBridge? _cookieBridge;
    private Task<AuthenticationState>? _hostAuthStateTask;
    private bool _hostBridgeConsumed;
    private ClaimsPrincipal? _cachedPrincipal;
    private string? _knownEmail;
    private string? _knownRole;

    public CookieAuthenticationStateProvider(
        IErrifyApiClient apiClient,
        AuthCookieStore cookieStore,
        IHttpContextAccessor? httpContextAccessor = null,
        ServerSideCookieBridge? cookieBridge = null)
    {
        _apiClient = apiClient;
        _cookieStore = cookieStore;
        _httpContextAccessor = httpContextAccessor;
        _cookieBridge = cookieBridge;
    }

    public void SetAuthenticationState(Task<AuthenticationState> authenticationStateTask)
    {
        _hostAuthStateTask = authenticationStateTask;
        _hostBridgeConsumed = false;

        if (authenticationStateTask.IsCompletedSuccessfully)
        {
            TryConsumeBridgePrincipal(authenticationStateTask.Result.User);
            _hostBridgeConsumed = true;
        }
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        if (_cachedPrincipal?.Identity?.IsAuthenticated == true)
        {
            return new AuthenticationState(_cachedPrincipal);
        }

        if (!_hostBridgeConsumed && _hostAuthStateTask is not null)
        {
            try
            {
                AuthenticationState hostState = await _hostAuthStateTask.ConfigureAwait(false);
                TryConsumeBridgePrincipal(hostState.User);
            }
            catch
            {
                // Ignore host bridge exceptions and fall back to HttpContext cookie seeding.
            }
            finally
            {
                _hostBridgeConsumed = true;
            }
        }

        _cookieStore.SeedFromHttpContext(_httpContextAccessor);

        if (!_cookieStore.HasAnyAuthCookie)
        {
            return new AuthenticationState(AnonymousPrincipal);
        }

        AuthenticationState? resolved = await TryResolvePrincipalAsync().ConfigureAwait(false);
        if (resolved is not null)
        {
            return resolved;
        }

        _cachedPrincipal = AnonymousPrincipal;
        return new AuthenticationState(AnonymousPrincipal);
    }

    public void NotifyUserAuthenticated(
        Guid userId,
        string email,
        string? role = null,
        bool isEmailVerified = false,
        bool requiresEmailVerification = false)
    {
        _knownEmail = email;
        _knownRole = string.IsNullOrWhiteSpace(role) ? "Learner" : role;
        _cachedPrincipal = BuildPrincipal(userId, email, _knownRole, isEmailVerified, requiresEmailVerification);
        NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(_cachedPrincipal)));
    }

    public async Task RefreshAuthenticationStateAsync()
    {
        _cachedPrincipal = null;
        AuthenticationState state = await GetAuthenticationStateAsync().ConfigureAwait(false);
        NotifyAuthenticationStateChanged(Task.FromResult(state));
    }

    public void NotifyUserLoggedOut()
    {
        _knownEmail = null;
        _knownRole = null;
        _cachedPrincipal = AnonymousPrincipal;
        _cookieStore.Clear();
        NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(AnonymousPrincipal)));
    }

    private void TryConsumeBridgePrincipal(ClaimsPrincipal? principal)
    {
        if (principal is null || _cookieBridge is null)
        {
            return;
        }

        string? bridgeId = principal.FindFirstValue(ServerSideCookieBridge.BridgeIdClaimType);
        if (_cookieBridge.TryGet(bridgeId, out string? accessToken, out string? refreshToken))
        {
            _cookieStore.SeedTokens(accessToken, refreshToken);
        }
    }

    private async Task<AuthenticationState?> TryResolvePrincipalAsync()
    {
        Task<ApiResult<AuthUserResponse>>? authMeTask = _apiClient.GetAuthMeAsync();
        if (authMeTask is not null)
        {
            ApiResult<AuthUserResponse>? authMeResult = await authMeTask.ConfigureAwait(false);
            if (authMeResult is not null)
            {
                if (authMeResult.IsSuccess && authMeResult.Value is not null)
                {
                    _knownEmail = authMeResult.Value.Email;
                    _knownRole = authMeResult.Value.Role;
                    _cachedPrincipal = BuildPrincipal(
                        authMeResult.Value.UserId,
                        _knownEmail,
                        _knownRole,
                        authMeResult.Value.IsEmailVerified,
                        authMeResult.Value.RequiresEmailVerification);
                    return new AuthenticationState(_cachedPrincipal);
                }

                if (authMeResult.StatusCode == 401)
                {
                    ApiResult<AuthUserResponse>? refreshResult = await SafeRefreshAsync().ConfigureAwait(false);
                    if (refreshResult is { IsSuccess: true, Value: not null })
                    {
                        _knownEmail = refreshResult.Value.Email;
                        _knownRole = refreshResult.Value.Role;
                        _cachedPrincipal = BuildPrincipal(
                            refreshResult.Value.UserId,
                            _knownEmail,
                            _knownRole,
                            refreshResult.Value.IsEmailVerified,
                            refreshResult.Value.RequiresEmailVerification);
                        return new AuthenticationState(_cachedPrincipal);
                    }

                    return null;
                }
            }
        }

        ApiResult<UserProfileViewModel>? profileResult = await SafeGetMeAsync().ConfigureAwait(false);
        if (profileResult is { IsSuccess: true, Value: not null })
        {
            _cachedPrincipal = BuildPrincipal(profileResult.Value.UserId, _knownEmail, _knownRole);
            return new AuthenticationState(_cachedPrincipal);
        }

        if (profileResult?.StatusCode == 401)
        {
            ApiResult<AuthUserResponse>? refreshResult = await SafeRefreshAsync().ConfigureAwait(false);
            if (refreshResult is { IsSuccess: true, Value: not null })
            {
                _knownEmail = refreshResult.Value.Email;
                _knownRole = refreshResult.Value.Role;
                ApiResult<UserProfileViewModel>? retriedProfile = await SafeGetMeAsync().ConfigureAwait(false);
                if (retriedProfile is { IsSuccess: true, Value: not null })
                {
                    _cachedPrincipal = BuildPrincipal(retriedProfile.Value.UserId, _knownEmail, _knownRole);
                    return new AuthenticationState(_cachedPrincipal);
                }
            }
        }

        return null;
    }

    private async Task<ApiResult<UserProfileViewModel>?> SafeGetMeAsync()
    {
        Task<ApiResult<UserProfileViewModel>>? task = _apiClient.GetMeAsync();
        return task is null ? null : await task.ConfigureAwait(false);
    }

    private async Task<ApiResult<AuthUserResponse>?> SafeRefreshAsync()
    {
        Task<ApiResult<AuthUserResponse>>? task = _apiClient.RefreshAsync();
        return task is null ? null : await task.ConfigureAwait(false);
    }

    private static ClaimsPrincipal BuildPrincipal(
        Guid userId,
        string? email,
        string? role,
        bool isEmailVerified = false,
        bool requiresEmailVerification = false)
    {
        string resolvedRole = string.IsNullOrWhiteSpace(role) ? "Learner" : role.Trim();

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new("sub", userId.ToString()),
            new(ClaimTypes.Role, resolvedRole),
            new("role", resolvedRole),
            new(EmailVerifiedClaimType, isEmailVerified ? "true" : "false"),
            new(RequiresEmailVerificationClaimType, requiresEmailVerification ? "true" : "false")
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
