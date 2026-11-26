using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Errify.Api.Infrastructure.Outbox;
using Errify.ErrorAnalysis.Infrastructure.Persistence;
using Errify.Gamification.Application.Models;
using Errify.Gamification.Infrastructure.Persistence;
using Errify.Identity.Infrastructure.Persistence;
using Errify.Learning.Application.Models;
using Errify.Learning.Contracts;
using Errify.Learning.Domain.Enums;
using Errify.Learning.Infrastructure.Persistence;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Infrastructure.Persistence;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Outbox;
using Errify.UserProfile.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Errify.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("Invariant", "INV-16")]
public sealed class GamificationOutboxFlowTests : IClassFixture<PostgresContainerFixture>, IAsyncLifetime
{
    private const string TestJwtIssuer = "Errify.IntegrationTests";
    private const string TestJwtAudience = "Errify.Clients";
    private const string TestJwtSigningKey = "errify-super-secure-integration-test-signing-key-2026";

    private static readonly JsonSerializerOptions WebJsonOptions = new(JsonSerializerDefaults.Web);

    private readonly PostgresContainerFixture _postgres;
    private WebApplicationFactory<Program>? _factory;

    public GamificationOutboxFlowTests(PostgresContainerFixture postgres)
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
                builder.UseSetting("Jwt:Issuer", TestJwtIssuer);
                builder.UseSetting("Jwt:Audience", TestJwtAudience);
                builder.UseSetting("Jwt:SigningKey", TestJwtSigningKey);
                builder.UseSetting("Jwt:AccessTokenMinutes", "15");
                builder.UseSetting("Jwt:RefreshTokenDays", "7");
                builder.ConfigureServices(services =>
                {
                    services.Configure<OutboxOptions>(options => options.EnableBackgroundPolling = false);
                });
            });

        using IServiceScope scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<OutboxDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<UserProfileDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<QuestionBankDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<LearningDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<ErrorAnalysisDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<GamificationDbContext>().Database.MigrateAsync();

        await _postgres.ResetDatabaseAsync();
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }
    }

    [Fact]
    public async Task EndToEnd_CompleteLearningSession_OutboxProcessor_IdempotentInbox_UpdatesXpAndStreak()
    {
        // Unauthenticated GET /api/v1/gamification/me must return 401
        using (HttpClient anonymous = _factory!.CreateClient())
        {
            HttpResponseMessage unauthResp = await anonymous.GetAsync("/api/v1/gamification/me");
            unauthResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        // 1. Seed 2 questions as Admin
        using HttpClient adminClient = _factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateSignedJwt(Guid.NewGuid(), role: "Admin"));

        AdminQuestionDto q1 = await SeedQuestionAsync(adminClient, "She ___ to work.", "THIRD_PERSON_S_MISSING");
        AdminQuestionDto q2 = await SeedQuestionAsync(adminClient, "He bought ___ apple.", "ARTICLE_A_AN_CONFUSION");
        var seededById = new Dictionary<Guid, AdminQuestionDto> { [q1.Id] = q1, [q2.Id] = q2 };

        // 2. Register & Login Learner
        using HttpClient learnerClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = true
        });

        HttpResponseMessage regResp = await learnerClient.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { Email = "gamification.learner@errify.vn", Password = "StrongPassword123!" });
        regResp.StatusCode.Should().Be(HttpStatusCode.Created);

        HttpResponseMessage loginResp = await learnerClient.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { Email = "gamification.learner@errify.vn", Password = "StrongPassword123!" });
        loginResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // 3. Start Session & submit 1 wrong + 1 correct answer -> Score = 1, Completed
        HttpResponseMessage startResp = await learnerClient.PostAsJsonAsync(
            "/api/v1/learning/sessions",
            new { QuestionCount = 2, ContentLevel = "A1" });
        startResp.StatusCode.Should().Be(HttpStatusCode.Created);
        LearningSessionDto? session = await startResp.Content.ReadFromJsonAsync<LearningSessionDto>(WebJsonOptions);
        session.Should().NotBeNull();

        SessionQuestionDto firstQ = session!.Questions[0];
        Guid wrongOpt = seededById[firstQ.QuestionId].AnswerOptions.First(o => !o.IsCorrect).Id;
        HttpResponseMessage wrongSubmit = await learnerClient.PostAsJsonAsync(
            $"/api/v1/learning/sessions/{session.SessionId}/questions/{firstQ.QuestionId}/submit",
            new { AnswerOptionId = wrongOpt });
        wrongSubmit.StatusCode.Should().Be(HttpStatusCode.OK);

        SessionQuestionDto secondQ = session.Questions[1];
        Guid rightOpt = seededById[secondQ.QuestionId].AnswerOptions.Single(o => o.IsCorrect).Id;
        HttpResponseMessage rightSubmit = await learnerClient.PostAsJsonAsync(
            $"/api/v1/learning/sessions/{session.SessionId}/questions/{secondQ.QuestionId}/submit",
            new { AnswerOptionId = rightOpt });
        rightSubmit.StatusCode.Should().Be(HttpStatusCode.OK);
        SubmitAnswerResultDto? completedResult = await rightSubmit.Content.ReadFromJsonAsync<SubmitAnswerResultDto>(WebJsonOptions);
        completedResult!.SessionStatus.Should().Be(LearningSessionStatus.Completed);
        completedResult.CurrentScore.Should().Be(1);

        // 4. Process Outbox -> IdempotentNotificationHandler updates GamificationProfile
        OutboxProcessor processor = _factory.Services.GetRequiredService<OutboxProcessor>();
        int processedCount = await processor.ProcessBatchAsync(CancellationToken.None);
        processedCount.Should().BeGreaterThanOrEqualTo(3);

        // 5. Verify Inbox Idempotency (INV-16): re-publishing LearningSessionCompletedIntegrationEvent must NOT double-award XP
        using (IServiceScope verifyScope = _factory.Services.CreateScope())
        {
            OutboxDbContext outboxDb = verifyScope.ServiceProvider.GetRequiredService<OutboxDbContext>();
            List<InboxMessage> inboxEntries = await outboxDb.InboxMessages
                .Where(i => i.HandlerName.Contains("LearningSessionCompletedIntegrationEventHandler"))
                .ToListAsync();
            inboxEntries.Should().ContainSingle();

            OutboxMessage completedOutbox = await outboxDb.OutboxMessages
                .SingleAsync(m => m.Type.Contains("LearningSessionCompletedIntegrationEvent"));
            LearningSessionCompletedIntegrationEvent? completedEvent =
                JsonSerializer.Deserialize<LearningSessionCompletedIntegrationEvent>(completedOutbox.Content);
            completedEvent.Should().NotBeNull();

            IDispatcher dispatcher = verifyScope.ServiceProvider.GetRequiredService<IDispatcher>();
            await dispatcher.PublishAsync(completedEvent!, CancellationToken.None);
        }

        // 6. GET /api/v1/gamification/me -> TotalXp == 10, CurrentStreak == 1, HighestStreak == 1
        HttpResponseMessage gamificationResp = await learnerClient.GetAsync("/api/v1/gamification/me");
        gamificationResp.StatusCode.Should().Be(HttpStatusCode.OK);

        GamificationProfileDto? profile =
            await gamificationResp.Content.ReadFromJsonAsync<GamificationProfileDto>(WebJsonOptions);
        profile.Should().NotBeNull();
        profile!.TotalXp.Should().Be(10);
        profile.CurrentStreak.Should().Be(1);
        profile.HighestStreak.Should().Be(1);
        profile.LastActiveDateUtc.Should().NotBeNull();
    }

    private static async Task<AdminQuestionDto> SeedQuestionAsync(
        HttpClient adminClient,
        string content,
        string patternCode)
    {
        HttpResponseMessage response = await adminClient.PostAsJsonAsync(
            "/api/v1/admin/questions",
            new
            {
                Content = content,
                ContentLevel = ContentLevel.A1,
                ExplanationVi = $"Giải thích cho {patternCode}.",
                AnswerOptions = new[]
                {
                    new { Text = "correct-opt", IsCorrect = true },
                    new { Text = "wrong-opt", IsCorrect = false }
                },
                ErrorPatternCodes = new[] { patternCode }
            });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<AdminQuestionDto>(WebJsonOptions))!;
    }

    private static string CreateSignedJwt(Guid userId, string role)
    {
        byte[] keyBytes = Encoding.UTF8.GetBytes(TestJwtSigningKey);
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(keyBytes),
            SecurityAlgorithms.HmacSha256);

        DateTimeOffset now = TimeProvider.System.GetUtcNow();
        Claim[] claims =
        [
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new("role", role)
        ];

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = TestJwtIssuer,
            Audience = TestJwtAudience,
            Subject = new ClaimsIdentity(claims),
            NotBefore = now.UtcDateTime.AddMinutes(-1),
            IssuedAt = now.UtcDateTime.AddMinutes(-1),
            Expires = now.UtcDateTime.AddMinutes(10),
            SigningCredentials = credentials
        };

        var handler = new JwtSecurityTokenHandler { SetDefaultTimesOnTokenCreation = false };
        return handler.WriteToken(handler.CreateToken(descriptor));
    }
}
