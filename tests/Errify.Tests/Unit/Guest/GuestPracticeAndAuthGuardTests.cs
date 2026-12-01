using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Bunit;
using Errify.Api.Infrastructure;
using Errify.Web.Components.Shared;
using Errify.Web.Services.Api;
using Errify.Web.Services.Auth;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Errify.Tests.Unit.Guest;

[Trait("Category", "Unit")]
public sealed class GuestPracticeAndAuthGuardTests
{
    [Fact]
    public void GuestPracticeQuotaStore_AllowsExactlyThreeAttemptsAndBlocksFourth()
    {
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        var store = new GuestPracticeQuotaStore(clock);

        var (ok1, s1) = store.TryConsume("vid:guest-1");
        var (ok2, s2) = store.TryConsume("vid:guest-1");
        var (ok3, s3) = store.TryConsume("vid:guest-1");
        var (ok4, s4) = store.TryConsume("vid:guest-1");

        ok1.Should().BeTrue();
        s1.RemainingAttempts.Should().Be(2);
        ok2.Should().BeTrue();
        s2.RemainingAttempts.Should().Be(1);
        ok3.Should().BeTrue();
        s3.RemainingAttempts.Should().Be(0);
        s3.IsLimitReached.Should().BeTrue();

        ok4.Should().BeFalse();
        s4.UsedAttempts.Should().Be(3);
        s4.IsLimitReached.Should().BeTrue();
    }

    [Fact]
    public async Task ApiEndpoints_GuestQuotaIsPublic_WhileAiAndVoiceReturn401()
    {
        await using var factory = new GuestTestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage quotaResp = await client.GetAsync("/api/v1/learning/guest/quota");
        quotaResp.StatusCode.Should().Be(HttpStatusCode.OK);

        GuestQuotaStatus? quota = await quotaResp.Content.ReadFromJsonAsync<GuestQuotaStatus>();
        quota.Should().NotBeNull();
        quota!.MaxAttempts.Should().Be(3);
        quota.RemainingAttempts.Should().Be(3);

        HttpResponseMessage ttsResp = await client.GetAsync("/api/v1/audio/tts?text=hello");
        ttsResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        HttpResponseMessage sttResp = await client.PostAsync("/api/v1/audio/stt", new MultipartFormDataContent());
        sttResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        HttpResponseMessage tutorResp = await client.PostAsJsonAsync(
            "/api/v1/tutor/chat",
            new { SessionId = Guid.NewGuid(), QuestionId = Guid.NewGuid(), Message = "explain" });
        tutorResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public void TtsPlayer_WhenGuestClicks_OpensAuthPromptWithoutCallingJsAudio()
    {
        using var ctx = new TestContext();
        var authPrompt = new AuthPromptService();
        ctx.Services.AddSingleton<AuthenticationStateProvider>(new AnonymousAuthStateProvider());
        ctx.Services.AddSingleton<IAuthPromptService>(authPrompt);

        var cut = ctx.RenderComponent<TtsPlayer>(parameters => parameters
            .Add(p => p.Text, "Hello world")
            .Add(p => p.ButtonText, "Nghe phát âm"));

        cut.Find("button.tts-btn").Click();

        authPrompt.IsOpen.Should().BeTrue();
        authPrompt.CurrentRequest?.ReasonMessage.Should().Contain("Voice");
    }

    [Fact]
    public void MicButton_WhenGuestClicks_OpensAuthPromptWithoutRecording()
    {
        using var ctx = new TestContext();
        var authPrompt = new AuthPromptService();
        ctx.JSInterop.Setup<bool>("errifyRecorder.isSupported").SetResult(true);
        ctx.Services.AddSingleton<AuthenticationStateProvider>(new AnonymousAuthStateProvider());
        ctx.Services.AddSingleton<IAuthPromptService>(authPrompt);
        ctx.Services.AddSingleton<IErrifyApiClient>(new ErrifyApiClient(new HttpClient
        {
            BaseAddress = new Uri("http://localhost:5000")
        }));

        var cut = ctx.RenderComponent<MicButton>(parameters => parameters
            .Add(p => p.ButtonText, "Thu âm luyện nói"));

        cut.Find("button.mic-btn").Click();

        authPrompt.IsOpen.Should().BeTrue();
        authPrompt.CurrentRequest?.ReasonMessage.Should().Contain("Voice");
    }

    private sealed class AnonymousAuthStateProvider : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync()
            => Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity())));
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class GuestTestApiFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Postgres"] = "",
                    ["Jwt:Issuer"] = "errify-test",
                    ["Jwt:Audience"] = "errify-test",
                    ["Jwt:SigningKey"] = "errify-super-secret-signing-key-32-bytes-minimum!!"
                });
            });
        }
    }
}
