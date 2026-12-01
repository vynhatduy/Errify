using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Commands.AiUsageAdmin;
using Errify.AIIntegration.Application.Models;
using Errify.AIIntegration.Application.Usage;
using Errify.AIIntegration.Domain;
using Errify.AIIntegration.Domain.Entities;
using Errify.AIIntegration.Infrastructure.AI;
using Errify.SharedKernel.Results;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;

namespace Errify.Tests.Unit.AIIntegration;

[Trait("Category", "Unit")]
public sealed class AiUsagePolicyAndGuardTests
{
    [Fact]
    public void CalculateCostUsd_ShouldComputeExpectedCostForChatTtsAndStt()
    {
        var now = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        AiUsagePolicy policy = AiUsagePolicy.CreateDefault(now);
        policy.Update(
            chatInputPricePerMillionUsd: 0.50m,
            chatOutputPricePerMillionUsd: 1.50m,
            ttsPricePerMillionCharsUsd: 15m,
            sttPricePerMinuteUsd: 0.006m,
            monthlyBudgetUsd: 10m,
            budgetEnforcement: AiBudgetEnforcement.Block,
            adminsExempt: true,
            tutorMaxCalls: 10,
            tutorWindowMinutes: 60,
            ttsMaxCalls: 20,
            ttsWindowMinutes: 60,
            sttMaxCalls: 5,
            sttWindowMinutes: 60,
            nowUtc: now,
            updatedByUserId: null);

        policy.CalculateCostUsd(AiFeature.Tutor, 1_000_000, 500_000, 0).Should().Be(1.25m);
        policy.CalculateCostUsd(AiFeature.Tts, 0, 0, 100_000).Should().Be(1.5m);
        policy.CalculateCostUsd(AiFeature.Stt, 0, 0, 2.5m).Should().Be(0.015m);
    }

    [Fact]
    public async Task Guard_ShouldEnforceSlidingWindowAndReleaseAfterWindowExpires()
    {
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        var store = new InMemoryAiUsageStore();
        AiUsagePolicy policy = AiUsagePolicy.CreateDefault(clock.UtcNow);
        policy.Update(0.15m, 0.6m, 15m, 0.006m, 0m, AiBudgetEnforcement.Block, true, 2, 60, 0, 60, 0, 60, clock.UtcNow, null);
        await store.UpsertPolicyAsync(policy);

        var context = new AiCallContext();
        Guid userId = Guid.NewGuid();
        context.Set(userId, isAdmin: false);

        IAiRuntimeSettingsProvider settings = CreateSettings(useRealAi: true);
        var guard = new AiUsageGuard(store, context, settings, clock);
        var recorder = new AiUsageRecorder(store, context, settings, clock);

        (await guard.CheckAsync(AiFeature.Tutor)).IsAllowed.Should().BeTrue();
        await recorder.RecordAsync(new AiUsageRecord(AiFeature.Tutor, "gpt-4o-mini", 100, 100, 0));

        clock.UtcNow = clock.UtcNow.AddMinutes(10);
        (await guard.CheckAsync(AiFeature.Tutor)).IsAllowed.Should().BeTrue();
        await recorder.RecordAsync(new AiUsageRecord(AiFeature.Tutor, "gpt-4o-mini", 100, 100, 0));

        clock.UtcNow = clock.UtcNow.AddMinutes(5);
        AiUsageDecision blocked = await guard.CheckAsync(AiFeature.Tutor);
        blocked.IsAllowed.Should().BeFalse();
        blocked.Error!.Code.Should().Be("AiUsage.RateLimited");
        blocked.RetryAfter.Should().BeCloseTo(TimeSpan.FromMinutes(45), TimeSpan.FromSeconds(1));

        clock.UtcNow = clock.UtcNow.AddMinutes(46);
        (await guard.CheckAsync(AiFeature.Tutor)).IsAllowed.Should().BeTrue();
    }

    [Fact]
    public async Task Guard_ShouldBlockWhenMonthlyBudgetExceeded_AndExemptAdmins_AndHonorUserOverride()
    {
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        var store = new InMemoryAiUsageStore();
        AiUsagePolicy policy = AiUsagePolicy.CreateDefault(clock.UtcNow);
        policy.Update(100_000m, 0m, 15m, 0.006m, 5m, AiBudgetEnforcement.Block, true, 1, 60, 0, 60, 0, 60, clock.UtcNow, null);
        await store.UpsertPolicyAsync(policy);

        var context = new AiCallContext();
        Guid userId = Guid.NewGuid();
        context.Set(userId, isAdmin: false);

        IAiRuntimeSettingsProvider settings = CreateSettings(useRealAi: true);
        var guard = new AiUsageGuard(store, context, settings, clock);
        var recorder = new AiUsageRecorder(store, context, settings, clock);

        // 1 call with 50 input tokens @ $100,000 / 1M tokens = $5.00 -> hits budget
        await recorder.RecordAsync(new AiUsageRecord(AiFeature.Tutor, "gpt-4o-mini", 50, 0, 0));

        AiUsageDecision overBudget = await guard.CheckAsync(AiFeature.Tutor);
        overBudget.IsAllowed.Should().BeFalse();
        overBudget.Error.Should().Be(AiUsageErrors.BudgetExceeded);

        // Admin is exempt
        context.Set(Guid.NewGuid(), isAdmin: true);
        (await guard.CheckAsync(AiFeature.Tutor)).IsAllowed.Should().BeTrue();

        // Raise budget, test per-user override giving user 5 calls instead of 1
        policy.Update(0.15m, 0.6m, 15m, 0.006m, 100m, AiBudgetEnforcement.Block, true, 1, 60, 0, 60, 0, 60, clock.UtcNow, null);
        await store.UpsertPolicyAsync(policy);

        context.Set(userId, isAdmin: false);
        (await guard.CheckAsync(AiFeature.Tutor)).IsAllowed.Should().BeFalse();

        var setOverrideHandler = new SetAiUserLimitOverrideCommandHandler(store, clock);
        Result<AiUserLimitOverrideDto> overrideResult = await setOverrideHandler.HandleAsync(
            new SetAiUserLimitOverrideCommand(userId, "Tutor", 5, 60));
        overrideResult.IsSuccess.Should().BeTrue();

        (await guard.CheckAsync(AiFeature.Tutor)).IsAllowed.Should().BeTrue();
    }

    [Fact]
    public async Task CachedTtsHit_ShouldNotConsumeUserQuota()
    {
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        var store = new InMemoryAiUsageStore();
        AiUsagePolicy policy = AiUsagePolicy.CreateDefault(clock.UtcNow);
        policy.Update(0.15m, 0.6m, 15m, 0.006m, 0m, AiBudgetEnforcement.Block, true, 0, 60, 1, 60, 0, 60, clock.UtcNow, null);
        await store.UpsertPolicyAsync(policy);

        var context = new AiCallContext();
        context.Set(Guid.NewGuid(), isAdmin: false);

        IAiRuntimeSettingsProvider settings = CreateSettings(useRealAi: false);
        var guard = new AiUsageGuard(store, context, settings, clock);
        var recorder = new AiUsageRecorder(store, context, settings, clock);

        IAiAudioGenerator fakeInner = Substitute.For<IAiAudioGenerator>();
        fakeInner.GenerateAudioAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([1, 2, 3]);

        var metered = new MeteredAiAudioGenerator(fakeInner, settings, guard, recorder);
        IDistributedCache cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var cached = new CachedAiAudioGenerator(
            metered,
            cache,
            Options.Create(new AiIntegrationOptions()),
            NullLogger<CachedAiAudioGenerator>.Instance);

        byte[] first = await cached.GenerateAudioAsync("Hello world", "alloy");
        byte[] second = await cached.GenerateAudioAsync("Hello world", "alloy");

        first.Should().Equal(1, 2, 3);
        second.Should().Equal(1, 2, 3);
        store.Logs.Should().HaveCount(1);
        store.Logs[0].CostUsd.Should().Be(0m);
    }

    [Fact]
    public async Task Endpoints_ShouldRequireAdminRole_AndReturn429WithRetryAfterWhenTutorRateLimited()
    {
        const string issuer = "Errify.UnitTests";
        const string audience = "Errify.Clients";
        const string signingKey = "errify-super-secure-unit-test-signing-key-2026";

        IAiUsageGuard mockGuard = Substitute.For<IAiUsageGuard>();
        mockGuard.CheckAsync(AiFeature.Tutor, Arg.Any<CancellationToken>())
            .Returns(new AiUsageDecision(
                false,
                AiUsageErrors.RateLimited(AiFeature.Tutor, 2, 60, TimeSpan.FromMinutes(15)),
                TimeSpan.FromMinutes(15)));

        await using WebApplicationFactory<Program> factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("Jwt:Issuer", issuer);
                builder.UseSetting("Jwt:Audience", audience);
                builder.UseSetting("Jwt:SigningKey", signingKey);
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<IAiUsageGuard>();
                    services.AddSingleton(mockGuard);
                });
            });

        using HttpClient learnerClient = factory.CreateClient();
        learnerClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateSignedJwt(Guid.NewGuid(), "Learner", issuer, audience, signingKey));

        HttpResponseMessage visitorsForbidden = await learnerClient.GetAsync("/api/v1/admin/analytics/visitors");
        visitorsForbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        HttpResponseMessage policyForbidden = await learnerClient.GetAsync("/api/v1/admin/ai-usage/policy");
        policyForbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        HttpResponseMessage tutorLimited = await learnerClient.PostAsJsonAsync(
            "/api/v1/tutor/chat",
            new { SessionId = Guid.NewGuid(), QuestionId = Guid.NewGuid(), Message = "Giải thích giúp mình" });

        tutorLimited.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        tutorLimited.Headers.TryGetValues("Retry-After", out IEnumerable<string>? retryValues).Should().BeTrue();
        retryValues!.First().Should().Be("900");
    }

    private static string CreateSignedJwt(Guid userId, string role, string issuer, string audience, string signingKey)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        DateTime now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims:
            [
                new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
                new Claim("role", role)
            ],
            notBefore: now.AddMinutes(-5),
            expires: now.AddHours(1),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static IAiRuntimeSettingsProvider CreateSettings(bool useRealAi)
    {
        IAiRuntimeSettingsProvider provider = Substitute.For<IAiRuntimeSettingsProvider>();
        provider.GetCurrentSnapshot().Returns(new EffectiveAiSettings(
            useRealAi,
            "OpenAI",
            "https://api.openai.com/v1/",
            "sk-test",
            "gpt-4o-mini",
            "tts-1",
            "whisper-1",
            "alloy",
            "Test",
            null));
        return provider;
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        public FixedTimeProvider(DateTimeOffset initial) => UtcNow = initial;
        public DateTimeOffset UtcNow { get; set; }
        public override DateTimeOffset GetUtcNow() => UtcNow;
    }

    private sealed class InMemoryAiUsageStore : IAiUsageStore
    {
        public AiUsagePolicy? Policy { get; private set; }
        public List<AiUsageLog> Logs { get; } = [];
        private readonly Dictionary<(Guid, AiFeature), AiUserLimitOverride> _overrides = [];

        public Task<AiUsagePolicy?> GetPolicyAsync(CancellationToken cancellationToken = default) => Task.FromResult(Policy);

        public Task UpsertPolicyAsync(AiUsagePolicy policy, CancellationToken cancellationToken = default)
        {
            Policy = policy;
            return Task.CompletedTask;
        }

        public Task AddLogAsync(AiUsageLog log, CancellationToken cancellationToken = default)
        {
            Logs.Add(log);
            return Task.CompletedTask;
        }

        public Task<AiCallWindowCount> CountCallsAsync(Guid userId, AiFeature feature, DateTimeOffset sinceUtc, CancellationToken cancellationToken = default)
        {
            List<AiUsageLog> matching = Logs
                .Where(x => x.UserId == userId && x.Feature == feature && x.CreatedAtUtc >= sinceUtc)
                .ToList();
            return Task.FromResult(new AiCallWindowCount(
                matching.Count,
                matching.Count == 0 ? null : matching.Min(x => x.CreatedAtUtc)));
        }

        public Task<decimal> SumCostAsync(DateTimeOffset fromUtc, CancellationToken cancellationToken = default)
        {
            decimal sum = Logs.Where(x => x.CreatedAtUtc >= fromUtc).Sum(x => x.CostUsd);
            return Task.FromResult(sum);
        }

        public Task<AiUsageAggregate> GetAggregateAsync(DateTimeOffset fromUtc, DateTimeOffset toUtc, int topUsers, CancellationToken cancellationToken = default)
        {
            List<AiUsageLog> slice = Logs.Where(x => x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc <= toUtc).ToList();
            List<AiFeatureUsageDto> byFeature = slice.GroupBy(x => x.Feature)
                .Select(g => new AiFeatureUsageDto(g.Key.ToString(), g.LongCount(), g.Sum(x => x.InputTokens), g.Sum(x => x.OutputTokens), g.Sum(x => x.CostUsd)))
                .ToList();
            List<AiUserUsageDto> top = slice.GroupBy(x => x.UserId)
                .Select(g => new AiUserUsageDto(g.Key, null, g.LongCount(), g.Sum(x => x.CostUsd)))
                .OrderByDescending(x => x.CostUsd)
                .Take(topUsers)
                .ToList();
            return Task.FromResult(new AiUsageAggregate(byFeature, top));
        }

        public Task<AiUserLimitOverride?> GetOverrideAsync(Guid userId, AiFeature feature, CancellationToken cancellationToken = default)
        {
            _overrides.TryGetValue((userId, feature), out AiUserLimitOverride? item);
            return Task.FromResult(item);
        }

        public Task<IReadOnlyList<AiUserLimitOverride>> ListOverridesAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<AiUserLimitOverride>>(_overrides.Values.ToList());
        }

        public Task UpsertOverrideAsync(AiUserLimitOverride limitOverride, CancellationToken cancellationToken = default)
        {
            _overrides[(limitOverride.UserId, limitOverride.Feature)] = limitOverride;
            return Task.CompletedTask;
        }

        public Task<bool> RemoveOverrideAsync(Guid userId, AiFeature feature, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_overrides.Remove((userId, feature)));
        }
    }
}
