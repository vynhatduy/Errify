using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Errify.AdaptiveLearning.Application.Models;
using Errify.AdaptiveLearning.Domain.Enums;
using Errify.AdaptiveLearning.Infrastructure.Persistence;
using Errify.Api.Infrastructure.Outbox;
using Errify.ErrorAnalysis.Domain.Entities;
using Errify.ErrorAnalysis.Infrastructure.Persistence;
using Errify.Identity.Infrastructure.Persistence;
using Errify.Learning.Infrastructure.Persistence;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Infrastructure.Persistence;
using Errify.UserProfile.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Errify.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("Invariant", "INV-01")]
public sealed class AdaptiveLearningDailyReviewTests : IClassFixture<PostgresContainerFixture>, IAsyncLifetime
{
    private const string TestJwtIssuer = "Errify.IntegrationTests";
    private const string TestJwtAudience = "Errify.Clients";
    private const string TestJwtSigningKey = "errify-super-secure-integration-test-signing-key-2026";

    private static readonly JsonSerializerOptions WebJsonOptions = new(JsonSerializerDefaults.Web);

    private readonly PostgresContainerFixture _postgres;
    private WebApplicationFactory<Program>? _factory;

    public AdaptiveLearningDailyReviewTests(PostgresContainerFixture postgres)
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
        await scope.ServiceProvider.GetRequiredService<AdaptiveLearningDbContext>().Database.MigrateAsync();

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
    public async Task EndToEnd_SeedErrorsAndQuestions_GenerateDailyReview_VerifyTargetedQuestionsAndGetToday()
    {
        // Unauthenticated requests must return 401
        using (HttpClient anonymous = _factory!.CreateClient())
        {
            HttpResponseMessage genUnauth = await anonymous.PostAsJsonAsync(
                "/api/v1/adaptive-learning/daily-reviews/generate",
                new { TargetQuestionCount = 12 });
            genUnauth.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

            HttpResponseMessage getUnauth = await anonymous.GetAsync("/api/v1/adaptive-learning/daily-reviews/today");
            getUnauth.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        // 1. Seed QuestionBank: 4 questions for each of 3 weak patterns (12 total) + 2 unrelated SPELLING_ERROR questions
        using HttpClient adminClient = _factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateSignedJwt(Guid.NewGuid(), role: "Admin"));

        string[] weakPatterns = ["THIRD_PERSON_S_MISSING", "ARTICLE_A_AN_CONFUSION", "PERFECT_VS_PAST_SIMPLE"];
        var expectedWeakQuestionIds = new HashSet<Guid>();
        var unrelatedQuestionIds = new HashSet<Guid>();

        foreach (string pattern in weakPatterns)
        {
            for (int i = 1; i <= 4; i++)
            {
                AdminQuestionDto q = await SeedQuestionAsync(adminClient, $"{pattern} question #{i}", pattern);
                expectedWeakQuestionIds.Add(q.Id);
            }
        }

        for (int i = 1; i <= 2; i++)
        {
            AdminQuestionDto unrelated = await SeedQuestionAsync(adminClient, $"SPELLING_ERROR unrelated #{i}", "SPELLING_ERROR");
            unrelatedQuestionIds.Add(unrelated.Id);
        }

        // 2. Register & Login Learner
        using HttpClient learnerClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = true
        });

        HttpResponseMessage regResp = await learnerClient.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { Email = "adaptive.learner@errify.vn", Password = "StrongPassword123!" });
        regResp.StatusCode.Should().Be(HttpStatusCode.Created);
        RegisterPayload? registered = await regResp.Content.ReadFromJsonAsync<RegisterPayload>(WebJsonOptions);
        registered.Should().NotBeNull();

        HttpResponseMessage loginResp = await learnerClient.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { Email = "adaptive.learner@errify.vn", Password = "StrongPassword123!" });
        loginResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // 3. Seed UserErrorRecords in PostgreSQL for the learner (Top 3 weak patterns + 1 lower-frequency pattern)
        using (IServiceScope seedScope = _factory.Services.CreateScope())
        {
            ErrorAnalysisDbContext errorDb = seedScope.ServiceProvider.GetRequiredService<ErrorAnalysisDbContext>();
            DateTimeOffset now = TimeProvider.System.GetUtcNow();

            UserErrorRecord r1 = UserErrorRecord.Create(Guid.NewGuid(), registered!.UserId, "THIRD_PERSON_S_MISSING", now);
            r1.RecordFailure(now.AddMinutes(1));
            r1.RecordFailure(now.AddMinutes(2));
            r1.RecordFailure(now.AddMinutes(3)); // FailedCount = 4

            UserErrorRecord r2 = UserErrorRecord.Create(Guid.NewGuid(), registered.UserId, "ARTICLE_A_AN_CONFUSION", now);
            r2.RecordFailure(now.AddMinutes(1));
            r2.RecordFailure(now.AddMinutes(2)); // FailedCount = 3

            UserErrorRecord r3 = UserErrorRecord.Create(Guid.NewGuid(), registered.UserId, "PERFECT_VS_PAST_SIMPLE", now);
            r3.RecordFailure(now.AddMinutes(1)); // FailedCount = 2

            UserErrorRecord r4 = UserErrorRecord.Create(Guid.NewGuid(), registered.UserId, "SPELLING_ERROR", now); // FailedCount = 1 (not in Top 3)

            await errorDb.UserErrorRecords.AddRangeAsync(r1, r2, r3, r4);
            await errorDb.SaveChangesAsync();
        }

        // 4. POST /api/v1/adaptive-learning/daily-reviews/generate -> 201 Created
        HttpResponseMessage generateResp = await learnerClient.PostAsJsonAsync(
            "/api/v1/adaptive-learning/daily-reviews/generate",
            new { TargetQuestionCount = 12 });
        generateResp.StatusCode.Should().Be(HttpStatusCode.Created);

        string generateRawJson = await generateResp.Content.ReadAsStringAsync();
        generateRawJson.ToLowerInvariant().Should().NotContain("iscorrect");
        generateRawJson.ToLowerInvariant().Should().NotContain("explanationvi");

        DailyReviewQueueDto? generatedQueue = JsonSerializer.Deserialize<DailyReviewQueueDto>(generateRawJson, WebJsonOptions);
        generatedQueue.Should().NotBeNull();
        generatedQueue!.UserId.Should().Be(registered!.UserId);
        generatedQueue.Status.Should().Be(DailyReviewQueueStatus.Pending);
        generatedQueue.Items.Should().HaveCount(12);
        generatedQueue.Items.Select(i => i.QuestionId).Should().OnlyHaveUniqueItems();

        foreach (DailyReviewItemDto item in generatedQueue.Items)
        {
            expectedWeakQuestionIds.Should().Contain(item.QuestionId);
            unrelatedQuestionIds.Should().NotContain(item.QuestionId);
            weakPatterns.Should().Contain(item.ErrorPatternCode);
            item.Options.Should().HaveCountGreaterThanOrEqualTo(2);
        }

        // 5. GET /api/v1/adaptive-learning/daily-reviews/today -> 200 OK
        HttpResponseMessage todayResp = await learnerClient.GetAsync("/api/v1/adaptive-learning/daily-reviews/today");
        todayResp.StatusCode.Should().Be(HttpStatusCode.OK);

        string todayRawJson = await todayResp.Content.ReadAsStringAsync();
        todayRawJson.ToLowerInvariant().Should().NotContain("iscorrect");
        todayRawJson.ToLowerInvariant().Should().NotContain("explanationvi");

        DailyReviewQueueDto? todayQueue = JsonSerializer.Deserialize<DailyReviewQueueDto>(todayRawJson, WebJsonOptions);
        todayQueue.Should().NotBeNull();
        todayQueue!.QueueId.Should().Be(generatedQueue.QueueId);
        todayQueue.Items.Should().HaveCount(12);

        // Verify PostgreSQL persistence in adaptive_learning schema
        using (IServiceScope verifyScope = _factory.Services.CreateScope())
        {
            AdaptiveLearningDbContext adaptiveDb = verifyScope.ServiceProvider.GetRequiredService<AdaptiveLearningDbContext>();
            var dbQueue = await adaptiveDb.DailyReviewQueues
                .Include(q => q.Items)
                .AsNoTracking()
                .SingleAsync(q => q.Id == generatedQueue.QueueId);

            dbQueue.Items.Should().HaveCount(12);
        }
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
                ExplanationVi = $"Giải thích tiếng Việt cho {patternCode}.",
                AnswerOptions = new[]
                {
                    new { Text = "correct-option", IsCorrect = true },
                    new { Text = "wrong-option", IsCorrect = false }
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

    private sealed record RegisterPayload(Guid UserId, string Email);
}
