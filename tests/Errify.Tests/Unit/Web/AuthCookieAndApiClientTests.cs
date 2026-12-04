using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Errify.Web.Models;
using Errify.Web.Services.Api;
using Errify.Web.Services.Auth;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Authorization;
using NSubstitute;

namespace Errify.Tests.Unit.Web;

[Trait("Category", "Unit")]
public sealed class AuthCookieAndApiClientTests
{
    [Fact]
    public async Task AuthCookieDelegatingHandler_ShouldCaptureSetCookieAndAttachOnSubsequentRequests()
    {
        var store = new AuthCookieStore();
        var stubHandler = new StubHttpMessageHandler((request, callIndex) =>
        {
            if (callIndex == 1)
            {
                var loginResponse = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"userId\":\"11111111-1111-1111-1111-111111111111\",\"email\":\"learner@errify.vn\"}", Encoding.UTF8, "application/json")
                };
                loginResponse.Headers.TryAddWithoutValidation(
                    "Set-Cookie",
                    "errify_access_token=jwt-abc; expires=Thu, 27 Nov 2026 00:00:00 GMT; path=/; secure; samesite=strict; httponly");
                loginResponse.Headers.TryAddWithoutValidation(
                    "Set-Cookie",
                    "errify_refresh_token=ref-xyz; expires=Thu, 03 Dec 2026 00:00:00 GMT; path=/; secure; samesite=strict; httponly");
                return loginResponse;
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json")
            };
        });

        var delegatingHandler = new AuthCookieDelegatingHandler(store)
        {
            InnerHandler = stubHandler
        };
        using var client = new HttpClient(delegatingHandler)
        {
            BaseAddress = new Uri("http://backend-api:8080")
        };

        await client.PostAsync("/api/v1/auth/login", new StringContent("{}"));
        await client.GetAsync("/api/v1/gamification/me");

        stubHandler.CapturedCookieHeaders.Should().HaveCount(2);
        stubHandler.CapturedCookieHeaders[1].Should().Contain("errify_access_token=jwt-abc");
        stubHandler.CapturedCookieHeaders[1].Should().Contain("errify_refresh_token=ref-xyz");
    }

    [Fact]
    public void AuthCookieStore_ShouldRemoveCookiesWhenExpiredOrMaxAgeZero()
    {
        var store = new AuthCookieStore();
        store.ApplySetCookieHeaders(
        [
            "errify_access_token=jwt-abc; path=/; httponly",
            "errify_refresh_token=ref-xyz; path=/; httponly"
        ]);
        store.BuildCookieHeader().Should().Contain("errify_access_token=jwt-abc");

        store.ApplySetCookieHeaders(
        [
            "errify_access_token=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/; httponly",
            "errify_refresh_token=gone; max-age=0; path=/; httponly"
        ]);

        store.BuildCookieHeader().Should().BeNull();
    }

    [Fact]
    public async Task AuthCookieDelegatingHandler_WhenAccessTokenExpired_ShouldAutoRefreshAndRetryOnce()
    {
        var store = new AuthCookieStore();
        store.SeedTokens("expired-jwt", "refresh-1");

        int refreshCallCount = 0;
        var stubHandler = new StubHttpMessageHandler((request, _) =>
        {
            if (request.RequestUri?.AbsolutePath == "/api/v1/auth/refresh")
            {
                Interlocked.Increment(ref refreshCallCount);
                var refreshResponse = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{}", Encoding.UTF8, "application/json")
                };
                refreshResponse.Headers.TryAddWithoutValidation(
                    "Set-Cookie",
                    "errify_access_token=fresh-jwt; path=/; httponly");
                refreshResponse.Headers.TryAddWithoutValidation(
                    "Set-Cookie",
                    "errify_refresh_token=refresh-2; path=/; httponly");
                return refreshResponse;
            }

            string? cookieHeader = request.Headers.TryGetValues("Cookie", out IEnumerable<string>? values)
                ? string.Join("; ", values)
                : null;

            if (cookieHeader is not null && cookieHeader.Contains("errify_access_token=fresh-jwt", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"ok\":true}", Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.Unauthorized);
        });

        var delegatingHandler = new AuthCookieDelegatingHandler(store)
        {
            InnerHandler = stubHandler
        };
        using var client = new HttpClient(delegatingHandler)
        {
            BaseAddress = new Uri("http://backend-api:8080")
        };

        HttpResponseMessage result = await client.GetAsync("/api/v1/gamification/me");

        result.StatusCode.Should().Be(HttpStatusCode.OK);
        refreshCallCount.Should().Be(1);
        store.BuildCookieHeader().Should().Contain("errify_access_token=fresh-jwt");
        store.BuildCookieHeader().Should().Contain("errify_refresh_token=refresh-2");
    }

    [Fact]
    public async Task CookieAuthenticationStateProvider_WhenUnauthorizedThenRefreshSucceeds_ShouldReturnAuthenticatedUser()
    {
        var userId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        var cookieStore = new AuthCookieStore();
        cookieStore.ApplySetCookieHeaders(["errify_refresh_token=valid-refresh; path=/; httponly"]);

        apiClient.GetMeAsync(Arg.Any<CancellationToken>())
            .Returns(
                ApiResult<UserProfileViewModel>.Failure(401, new ApiProblemDetails { Title = "Unauthorized", Status = 401 }),
                ApiResult<UserProfileViewModel>.Success(
                    new UserProfileViewModel(
                        userId,
                        new UserSettingsViewModel("vi", "vi", 0, 0, "Asia/Ho_Chi_Minh"),
                        DateTimeOffset.Parse("2026-11-26T10:00:00Z")),
                    200));

        apiClient.RefreshAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<AuthUserResponse>.Success(new AuthUserResponse(userId, "learner@errify.vn"), 200));

        var provider = new CookieAuthenticationStateProvider(apiClient, cookieStore);

        AuthenticationState state = await provider.GetAuthenticationStateAsync();

        state.User.Identity.Should().NotBeNull();
        state.User.Identity!.IsAuthenticated.Should().BeTrue();
        state.User.FindFirst(ClaimTypes.NameIdentifier)?.Value.Should().Be(userId.ToString());
        state.User.Identity.Name.Should().Be("learner@errify.vn");
    }

    [Fact]
    public async Task CookieAuthenticationStateProvider_NotifyLoginAndLogout_ShouldRaiseStateChanged()
    {
        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        var cookieStore = new AuthCookieStore();
        cookieStore.ApplySetCookieHeaders(["errify_access_token=jwt; path=/; httponly"]);
        var provider = new CookieAuthenticationStateProvider(apiClient, cookieStore);

        int changedCount = 0;
        provider.AuthenticationStateChanged += _ => changedCount++;

        var userId = Guid.NewGuid();
        provider.NotifyUserAuthenticated(userId, "hocvien@errify.vn");
        AuthenticationState authedState = await provider.GetAuthenticationStateAsync();
        authedState.User.Identity!.IsAuthenticated.Should().BeTrue();
        authedState.User.Identity.Name.Should().Be("hocvien@errify.vn");

        provider.NotifyUserLoggedOut();
        apiClient.GetMeAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<UserProfileViewModel>.Failure(401, new ApiProblemDetails { Title = "Unauthorized", Status = 401 }));

        AuthenticationState loggedOutState = await provider.GetAuthenticationStateAsync();
        loggedOutState.User.Identity!.IsAuthenticated.Should().BeFalse();
        cookieStore.BuildCookieHeader().Should().BeNull();
        changedCount.Should().Be(2);
    }

    [Fact]
    public async Task ErrifyApiClient_ShouldParseRfc7807ProblemDetailsAndDeserializeBackendDtos()
    {
        var sessionId = Guid.NewGuid();
        var questionId = Guid.NewGuid();
        var optionId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var handler = new StubHttpMessageHandler((request, _) =>
        {
            string path = request.RequestUri!.AbsolutePath;
            if (path == "/api/v1/auth/login")
            {
                return new HttpResponseMessage(HttpStatusCode.Unauthorized)
                {
                    Content = new StringContent(
                        """
                        {
                          "type": "https://httpstatuses.io/401",
                          "title": "Unauthorized",
                          "status": 401,
                          "detail": "Email hoặc mật khẩu không chính xác.",
                          "errorCode": "Identity.InvalidCredentials",
                          "correlationId": "corr-123"
                        }
                        """,
                        Encoding.UTF8,
                        "application/problem+json")
                };
            }

            if (path == "/api/v1/learning/sessions")
            {
                string payload = JsonSerializer.Serialize(new
                {
                    SessionId = sessionId,
                    UserId = userId,
                    Status = 1,
                    Score = 0,
                    TotalQuestions = 1,
                    StartedAtUtc = DateTimeOffset.Parse("2026-11-26T10:00:00Z"),
                    CompletedAtUtc = (DateTimeOffset?)null,
                    Questions = new[]
                    {
                        new
                        {
                            QuestionId = questionId,
                            OrderIndex = 0,
                            Content = "She ___ every day.",
                            ContentLevel = "A1",
                            Status = 1,
                            SubmittedAnswerOptionId = (Guid?)null,
                            Options = new[]
                            {
                                new { OptionId = optionId, Text = "walks", DisplayOrder = 0 }
                            }
                        }
                    }
                });

                return new HttpResponseMessage(HttpStatusCode.Created)
                {
                    Content = new StringContent(payload, Encoding.UTF8, "application/json")
                };
            }

            if (path == $"/api/v1/learning/sessions/{sessionId}/questions/{questionId}/submit")
            {
                string payload = JsonSerializer.Serialize(new
                {
                    SessionId = sessionId,
                    QuestionId = questionId,
                    SubmittedAnswerOptionId = optionId,
                    IsCorrect = true,
                    ExplanationVi = "Ngôi thứ ba số ít ở thì hiện tại đơn phải chia động từ.",
                    CurrentScore = 1,
                    SessionStatus = 2
                });

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(payload, Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://localhost:5000")
        };
        var apiClient = new ErrifyApiClient(httpClient);

        ApiResult<AuthUserResponse> failedLogin = await apiClient.LoginAsync("a@b.vn", "wrong", CancellationToken.None);
        failedLogin.IsSuccess.Should().BeFalse();
        failedLogin.StatusCode.Should().Be(401);
        failedLogin.Problem.Should().NotBeNull();
        failedLogin.Problem!.ErrorCode.Should().Be("Identity.InvalidCredentials");
        failedLogin.Problem.CorrelationId.Should().Be("corr-123");
        failedLogin.Problem.Detail.Should().Contain("không chính xác");

        ApiResult<LearningSessionViewModel> started = await apiClient.StartSessionAsync(1, "A1", CancellationToken.None);
        started.IsSuccess.Should().BeTrue();
        started.Value!.Status.Should().Be(LearningSessionStatusView.Active);
        started.Value.Questions.Should().ContainSingle();
        started.Value.Questions[0].Options.Should().ContainSingle(o => o.Text == "walks");

        ApiResult<SubmitAnswerResultViewModel> submitted = await apiClient.SubmitAnswerAsync(sessionId, questionId, optionId, CancellationToken.None);
        submitted.IsSuccess.Should().BeTrue();
        submitted.Value!.IsCorrect.Should().BeTrue();
        submitted.Value.SessionStatus.Should().Be(LearningSessionStatusView.Completed);
        submitted.Value.ExplanationVi.Should().Contain("Ngôi thứ ba số ít");
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, int, HttpResponseMessage> _responder;
        private int _callCount;

        public StubHttpMessageHandler(Func<HttpRequestMessage, int, HttpResponseMessage> responder)
        {
            _responder = responder;
        }

        public List<string> CapturedCookieHeaders { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            _callCount++;
            string cookieHeader = request.Headers.TryGetValues("Cookie", out IEnumerable<string>? values)
                ? string.Join("; ", values)
                : string.Empty;
            CapturedCookieHeaders.Add(cookieHeader);

            return Task.FromResult(_responder(request, _callCount));
        }
    }
}
