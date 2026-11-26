using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Errify.Api.Infrastructure.Outbox;
using Errify.Identity.Infrastructure.Persistence;
using Errify.Learning.Application.Models;
using Errify.Learning.Domain.Enums;
using Errify.Learning.Infrastructure.Persistence;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Infrastructure.Persistence;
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
[Trait("Invariant", "INV-01")]
[Trait("Invariant", "INV-16")]
public sealed class LearningSessionTests : IClassFixture<PostgresContainerFixture>, IAsyncLifetime
{
    private const string TestJwtIssuer = "Errify.IntegrationTests";
    private const string TestJwtAudience = "Errify.Clients";
    private const string TestJwtSigningKey = "errify-super-secure-integration-test-signing-key-2026";

    private static readonly JsonSerializerOptions WebJsonOptions = new(JsonSerializerDefaults.Web);

    private readonly PostgresContainerFixture _postgres;
    private WebApplicationFactory<Program>? _factory;

    public LearningSessionTests(PostgresContainerFixture postgres)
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
    public async Task EndToEnd_RegisterLearner_StartSession_AntiLeakage_Idor_SubmitWrongAndRight_OutboxEvent()
    {
        // 1. Seed 2 questions as Admin via QuestionBank Admin API
        using HttpClient adminClient = _factory!.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateSignedJwt(Guid.NewGuid(), role: "Admin"));

        AdminQuestionDto seededQ1 = await SeedQuestionAsync(
            adminClient,
            "She ___ to work every day.",
            ContentLevel.A1,
            "Ngôi thứ ba số ít 'She' dùng 'goes'.",
            [("goes", true), ("go", false)],
            ["THIRD_PERSON_S_MISSING"]);

        AdminQuestionDto seededQ2 = await SeedQuestionAsync(
            adminClient,
            "He bought ___ umbrella.",
            ContentLevel.A1,
            "Dùng 'an' trước âm nguyên âm.",
            [("an", true), ("a", false)],
            ["ARTICLE_A_AN_CONFUSION"]);

        var seededById = new Dictionary<Guid, AdminQuestionDto>
        {
            [seededQ1.Id] = seededQ1,
            [seededQ2.Id] = seededQ2
        };

        // 2. Register & Login Learner A using cookie client
        using HttpClient learnerAClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = true
        });

        HttpResponseMessage regResp = await learnerAClient.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { Email = "session.learner@errify.vn", Password = "StrongPassword123!" });
        regResp.StatusCode.Should().Be(HttpStatusCode.Created);

        HttpResponseMessage loginResp = await learnerAClient.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { Email = "session.learner@errify.vn", Password = "StrongPassword123!" });
        loginResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Anonymous request must get 401
        using (HttpClient anonymous = _factory.CreateClient())
        {
            HttpResponseMessage unauthResp = await anonymous.PostAsJsonAsync(
                "/api/v1/learning/sessions",
                new { QuestionCount = 2 });
            unauthResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        // 3. Learner A starts a session
        HttpResponseMessage startResp = await learnerAClient.PostAsJsonAsync(
            "/api/v1/learning/sessions",
            new { QuestionCount = 2, ContentLevel = "A1" });
        startResp.StatusCode.Should().Be(HttpStatusCode.Created);

        string startRawJson = await startResp.Content.ReadAsStringAsync();
        AssertNoAnswerLeakageInRawJson(startRawJson);

        LearningSessionDto? startedSession = JsonSerializer.Deserialize<LearningSessionDto>(startRawJson, WebJsonOptions);
        startedSession.Should().NotBeNull();
        startedSession!.Status.Should().Be(LearningSessionStatus.Active);
        startedSession.Score.Should().Be(0);
        startedSession.Questions.Should().HaveCount(2);

        // 4. GET /api/v1/learning/sessions/{id} must not leak IsCorrect or explanations (INV-01)
        HttpResponseMessage getSessionResp = await learnerAClient.GetAsync($"/api/v1/learning/sessions/{startedSession.SessionId}");
        getSessionResp.StatusCode.Should().Be(HttpStatusCode.OK);
        string getRawJson = await getSessionResp.Content.ReadAsStringAsync();
        AssertNoAnswerLeakageInRawJson(getRawJson);

        // 5. IDOR check: Learner B cannot read or submit into Learner A's session
        using HttpClient learnerBClient = _factory.CreateClient();
        learnerBClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateSignedJwt(Guid.NewGuid(), role: "Learner"));

        HttpResponseMessage idorGetResp = await learnerBClient.GetAsync($"/api/v1/learning/sessions/{startedSession.SessionId}");
        idorGetResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 6. Submit WRONG answer to first question -> IsCorrect=false, Explanation returned, Outbox QuestionFailedIntegrationEvent created
        SessionQuestionDto firstQuestion = startedSession.Questions[0];
        AdminQuestionDto firstSeed = seededById[firstQuestion.QuestionId];
        Guid wrongOptionId = firstSeed.AnswerOptions.First(o => !o.IsCorrect).Id;

        HttpResponseMessage wrongSubmitResp = await learnerAClient.PostAsJsonAsync(
            $"/api/v1/learning/sessions/{startedSession.SessionId}/questions/{firstQuestion.QuestionId}/submit",
            new { AnswerOptionId = wrongOptionId });

        wrongSubmitResp.StatusCode.Should().Be(HttpStatusCode.OK);
        SubmitAnswerResultDto? wrongResult = await wrongSubmitResp.Content.ReadFromJsonAsync<SubmitAnswerResultDto>(WebJsonOptions);
        wrongResult.Should().NotBeNull();
        wrongResult!.IsCorrect.Should().BeFalse();
        wrongResult.ExplanationVi.Should().Be(firstSeed.ExplanationVi);
        wrongResult.CurrentScore.Should().Be(0);
        wrongResult.SessionStatus.Should().Be(LearningSessionStatus.Active);

        // Verify Outbox contains QuestionFailedIntegrationEvent with ErrorPatternCode (INV-16)
        using (IServiceScope verifyOutboxScope = _factory.Services.CreateScope())
        {
            OutboxDbContext outboxDb = verifyOutboxScope.ServiceProvider.GetRequiredService<OutboxDbContext>();
            List<OutboxMessage> outboxMessages = await outboxDb.OutboxMessages
                .Where(m => m.Type.Contains("QuestionFailedIntegrationEvent"))
                .ToListAsync();

            outboxMessages.Should().ContainSingle();
            outboxMessages[0].Content.Should().Contain(firstSeed.ErrorPatternCodes[0]);
        }

        // 7. Submit CORRECT answer to second question -> IsCorrect=true, Score=1, Session Completed
        SessionQuestionDto secondQuestion = startedSession.Questions[1];
        AdminQuestionDto secondSeed = seededById[secondQuestion.QuestionId];
        Guid correctOptionId = secondSeed.AnswerOptions.Single(o => o.IsCorrect).Id;

        HttpResponseMessage rightSubmitResp = await learnerAClient.PostAsJsonAsync(
            $"/api/v1/learning/sessions/{startedSession.SessionId}/questions/{secondQuestion.QuestionId}/submit",
            new { AnswerOptionId = correctOptionId });

        rightSubmitResp.StatusCode.Should().Be(HttpStatusCode.OK);
        SubmitAnswerResultDto? rightResult = await rightSubmitResp.Content.ReadFromJsonAsync<SubmitAnswerResultDto>(WebJsonOptions);
        rightResult.Should().NotBeNull();
        rightResult!.IsCorrect.Should().BeTrue();
        rightResult.ExplanationVi.Should().Be(secondSeed.ExplanationVi);
        rightResult.CurrentScore.Should().Be(1);
        rightResult.SessionStatus.Should().Be(LearningSessionStatus.Completed);

        // Verify PostgreSQL persisted state in learning schema
        using (IServiceScope verifyLearningScope = _factory.Services.CreateScope())
        {
            LearningDbContext learningDb = verifyLearningScope.ServiceProvider.GetRequiredService<LearningDbContext>();
            var dbSession = await learningDb.LearningSessions
                .Include(s => s.Questions)
                .AsNoTracking()
                .SingleAsync(s => s.Id == startedSession.SessionId);

            dbSession.Status.Should().Be(LearningSessionStatus.Completed);
            dbSession.Score.Should().Be(1);
            dbSession.CompletedAtUtc.Should().NotBeNull();
            dbSession.Questions.Should().HaveCount(2);
        }
    }

    private static async Task<AdminQuestionDto> SeedQuestionAsync(
        HttpClient adminClient,
        string content,
        ContentLevel level,
        string explanationVi,
        (string Text, bool IsCorrect)[] options,
        string[] patternCodes)
    {
        HttpResponseMessage response = await adminClient.PostAsJsonAsync(
            "/api/v1/admin/questions",
            new
            {
                Content = content,
                ContentLevel = level,
                ExplanationVi = explanationVi,
                AnswerOptions = options.Select(o => new { o.Text, o.IsCorrect }).ToArray(),
                ErrorPatternCodes = patternCodes
            });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<AdminQuestionDto>(WebJsonOptions))!;
    }

    private static void AssertNoAnswerLeakageInRawJson(string rawJson)
    {
        string lower = rawJson.ToLowerInvariant();
        lower.Should().NotContain("iscorrect");
        lower.Should().NotContain("correctanswer");
        lower.Should().NotContain("correctoption");
        lower.Should().NotContain("explanationvi");
        lower.Should().NotContain("errorpattern");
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
