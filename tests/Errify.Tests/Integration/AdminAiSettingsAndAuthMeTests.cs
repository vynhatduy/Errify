using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Models;
using Errify.AIIntegration.Infrastructure.Persistence;
using Errify.Identity.Infrastructure.Persistence;
using Errify.Identity.Infrastructure.Security;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Errify.Tests.Integration;

[Trait("Category", "Integration")]
public sealed class AdminAiSettingsAndAuthMeTests : IClassFixture<PostgresContainerFixture>, IAsyncLifetime
{
    private static readonly JsonSerializerOptions WebJsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly PostgresContainerFixture _postgres;
    private WebApplicationFactory<Program>? _factory;

    public AdminAiSettingsAndAuthMeTests(PostgresContainerFixture postgres)
    {
        _postgres = postgres;
    }

    public async Task InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("ConnectionStrings:Postgres", _postgres.ConnectionString);
                builder.UseSetting("Jwt:Issuer", "Errify.IntegrationTests");
                builder.UseSetting("Jwt:Audience", "Errify.Clients");
                builder.UseSetting("Jwt:SigningKey", "errify-super-secure-integration-test-signing-key-2026");
                builder.UseSetting("Jwt:AccessTokenMinutes", "15");
                builder.UseSetting("Jwt:RefreshTokenDays", "7");
                builder.UseSetting("AdminBootstrap:Email", "admin@errify.vn");
                builder.UseSetting("AdminBootstrap:Password", "AdminStrongPass123!");
                builder.UseSetting("AiOptions:EncryptionKey", "integration-test-ai-encryption-secret-key-2026");
                builder.UseSetting("RateLimiting:LoginPermitLimit", "100");
            });

        // Trigger host initialization (Development auto-migration across all 10 schemas) before resetting tables
        using HttpClient warmupClient = _factory.CreateClient();
        HttpResponseMessage health = await warmupClient.GetAsync("/health");
        health.StatusCode.Should().Be(HttpStatusCode.OK);

        await _postgres.ResetDatabaseAsync();

        await using AsyncServiceScope seedScope = _factory.Services.CreateAsyncScope();
        AdminBootstrapSeeder seeder = seedScope.ServiceProvider.GetRequiredService<AdminBootstrapSeeder>();
        await seeder.SeedAsync();

        IAiRuntimeSettingsProvider runtimeSettings = seedScope.ServiceProvider.GetRequiredService<IAiRuntimeSettingsProvider>();
        runtimeSettings.Invalidate();
        await runtimeSettings.GetEffectiveSettingsAsync();
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }
    }

    [Fact]
    public async Task AuthMe_And_AdminAiSettings_ShouldEnforceRolesEncryptKeysAndHotReload()
    {
        // 1. Register regular Learner
        using HttpClient learnerClient = CreateCookieClient();
        HttpResponseMessage registerResp = await learnerClient.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { Email = "learner@errify.vn", Password = "LearnerStrongPass123!" });
        registerResp.StatusCode.Should().Be(HttpStatusCode.Created);

        HttpResponseMessage learnerLogin = await learnerClient.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { Email = "learner@errify.vn", Password = "LearnerStrongPass123!" });
        learnerLogin.StatusCode.Should().Be(HttpStatusCode.OK);

        // /api/v1/auth/me returns Learner role; /api/v1/admin/ai-settings returns 403 Forbidden
        HttpResponseMessage learnerMeResp = await learnerClient.GetAsync("/api/v1/auth/me");
        learnerMeResp.StatusCode.Should().Be(HttpStatusCode.OK);
        AuthMePayload? learnerMe = await learnerMeResp.Content.ReadFromJsonAsync<AuthMePayload>(WebJsonOptions);
        learnerMe.Should().NotBeNull();
        learnerMe!.Email.Should().Be("learner@errify.vn");
        learnerMe.Role.Should().Be("Learner");

        HttpResponseMessage forbiddenResp = await learnerClient.GetAsync("/api/v1/admin/ai-settings");
        forbiddenResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 2. Anonymous user receives 401 Unauthorized
        using HttpClient anonymousClient = CreateCookieClient();
        HttpResponseMessage unauthResp = await anonymousClient.GetAsync("/api/v1/admin/ai-settings");
        unauthResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 3. Seeded Bootstrap Admin logs in & calls /api/v1/auth/me -> Admin role
        using HttpClient adminClient = CreateCookieClient();
        HttpResponseMessage adminLogin = await adminClient.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { Email = "admin@errify.vn", Password = "AdminStrongPass123!" });
        adminLogin.StatusCode.Should().Be(HttpStatusCode.OK);

        HttpResponseMessage adminMeResp = await adminClient.GetAsync("/api/v1/auth/me");
        adminMeResp.StatusCode.Should().Be(HttpStatusCode.OK);
        AuthMePayload? adminMe = await adminMeResp.Content.ReadFromJsonAsync<AuthMePayload>(WebJsonOptions);
        adminMe.Should().NotBeNull();
        adminMe!.Role.Should().Be("Admin");

        // 4. Admin saves new AI configuration -> encrypted in PostgreSQL, masked in GET, live in IAiRuntimeSettingsProvider
        const string secretKey = "sk-live-secret-key-987654";
        HttpResponseMessage putResp = await adminClient.PutAsJsonAsync(
            "/api/v1/admin/ai-settings",
            new
            {
                UseRealAi = true,
                Provider = "Gemini",
                BaseUrl = "https://generativelanguage.googleapis.com/v1beta/openai",
                NewApiKey = secretKey,
                ClearApiKey = false,
                ChatModel = "gemini-2.5-flash",
                TtsModel = "tts-1",
                SttModel = "whisper-1",
                DefaultVoice = "nova"
            });
        putResp.StatusCode.Should().Be(HttpStatusCode.OK);

        AdminAiSettingsDto? updatedDto = await putResp.Content.ReadFromJsonAsync<AdminAiSettingsDto>(WebJsonOptions);
        updatedDto.Should().NotBeNull();
        updatedDto!.UseRealAi.Should().BeTrue();
        updatedDto.Provider.Should().Be("Gemini");
        updatedDto.BaseUrl.Should().Be("https://generativelanguage.googleapis.com/v1beta/openai/");
        updatedDto.HasApiKey.Should().BeTrue();
        updatedDto.MaskedApiKey.Should().Be("••••••••7654");
        updatedDto.Source.Should().Be("Database");

        // Verify GET never leaks plaintext API key
        string rawGetJson = await adminClient.GetStringAsync("/api/v1/admin/ai-settings");
        rawGetJson.Should().NotContain(secretKey);

        // Verify PostgreSQL row stores encrypted key (never plaintext) & runtime provider hot-reloaded
        using IServiceScope scope = _factory!.Services.CreateScope();
        AiIntegrationDbContext aiDb = scope.ServiceProvider.GetRequiredService<AiIntegrationDbContext>();
        var dbRow = await aiDb.AiProviderConfigurations.AsNoTracking().SingleAsync();
        dbRow.EncryptedApiKey.Should().NotBeNullOrWhiteSpace();
        dbRow.EncryptedApiKey.Should().NotContain(secretKey);

        IAiRuntimeSettingsProvider runtimeSettings = scope.ServiceProvider.GetRequiredService<IAiRuntimeSettingsProvider>();
        EffectiveAiSettings effective = await runtimeSettings.GetEffectiveSettingsAsync();
        effective.UseRealAi.Should().BeTrue();
        effective.Provider.Should().Be("Gemini");
        effective.ChatModel.Should().Be("gemini-2.5-flash");
        effective.ApiKey.Should().Be(secretKey);

        // 5. Admin User Management endpoints: list, promote Learner -> Admin, prevent self-demotion, demote back, unlock locked user
        HttpResponseMessage listUsersResp = await adminClient.GetAsync("/api/v1/admin/users");
        listUsersResp.StatusCode.Should().Be(HttpStatusCode.OK);
        AdminUsersPagePayload? usersPage = await listUsersResp.Content.ReadFromJsonAsync<AdminUsersPagePayload>(WebJsonOptions);
        usersPage.Should().NotBeNull();
        usersPage!.TotalCount.Should().Be(2);
        usersPage.AdminCount.Should().Be(1);

        HttpResponseMessage promoteResp = await adminClient.PatchAsJsonAsync(
            $"/api/v1/admin/users/{learnerMe.UserId}/role",
            new { Role = "Admin" });
        promoteResp.StatusCode.Should().Be(HttpStatusCode.OK);

        HttpResponseMessage selfDemoteResp = await adminClient.PatchAsJsonAsync(
            $"/api/v1/admin/users/{adminMe.UserId}/role",
            new { Role = "Learner" });
        selfDemoteResp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        HttpResponseMessage demoteResp = await adminClient.PatchAsJsonAsync(
            $"/api/v1/admin/users/{learnerMe.UserId}/role",
            new { Role = "Learner" });
        demoteResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Trigger lockout for learner@errify.vn, then unlock via admin endpoint
        for (int i = 0; i < 5; i++)
        {
            await anonymousClient.PostAsJsonAsync(
                "/api/v1/auth/login",
                new { Email = "learner@errify.vn", Password = "WrongPassword!" });
        }

        HttpResponseMessage lockedResp = await anonymousClient.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { Email = "learner@errify.vn", Password = "LearnerStrongPass123!" });
        lockedResp.StatusCode.Should().Be(HttpStatusCode.Locked);

        HttpResponseMessage unlockResp = await adminClient.PostAsync(
            $"/api/v1/admin/users/{learnerMe.UserId}/unlock",
            content: null);
        unlockResp.StatusCode.Should().Be(HttpStatusCode.OK);

        HttpResponseMessage unlockedLoginResp = await anonymousClient.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { Email = "learner@errify.vn", Password = "LearnerStrongPass123!" });
        unlockedLoginResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // 6. Admin QuestionBank Stats endpoint reflects manually created questions
        HttpResponseMessage createQuestionResp = await adminClient.PostAsJsonAsync(
            "/api/v1/admin/questions",
            new
            {
                Content = "He ___ coffee every morning.",
                ContentLevel = 3,
                ExplanationVi = "Ngôi thứ ba số ít chia động từ thêm s.",
                AnswerOptions = new[]
                {
                    new { Text = "drinks", IsCorrect = true },
                    new { Text = "drink", IsCorrect = false }
                },
                ErrorPatternCodes = new[] { "THIRD_PERSON_S_MISSING" }
            });
        createQuestionResp.StatusCode.Should().Be(HttpStatusCode.Created);

        HttpResponseMessage statsResp = await adminClient.GetAsync("/api/v1/admin/questions/stats");
        statsResp.StatusCode.Should().Be(HttpStatusCode.OK);
        AdminQuestionStatsPayload? stats = await statsResp.Content.ReadFromJsonAsync<AdminQuestionStatsPayload>(WebJsonOptions);
        stats.Should().NotBeNull();
        stats!.TotalQuestions.Should().Be(1);
        stats.ManualCount.Should().Be(1);
        stats.ByLevel["B1"].Should().Be(1);
    }

    private HttpClient CreateCookieClient()
    {
        return _factory!.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = true,
            AllowAutoRedirect = false
        });
    }

    private sealed record AuthMePayload(Guid UserId, string Email, string Role);

    private sealed record AdminUserPayload(Guid Id, string Email, string Role, bool IsLockedOut);

    private sealed record AdminUsersPagePayload(
        IReadOnlyList<AdminUserPayload> Users,
        int TotalCount,
        int AdminCount,
        int VerifiedCount,
        int LockedOutCount);

    private sealed record AdminQuestionStatsPayload(
        int TotalQuestions,
        int ManualCount,
        int JsonImportCount,
        int AiGeneratedCount,
        IReadOnlyDictionary<string, int> ByLevel);
}
