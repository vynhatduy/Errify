using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Errify.Api.Infrastructure.Outbox;
using Errify.ErrorAnalysis.Application.Models;
using Errify.ErrorAnalysis.Infrastructure.Persistence;
using Errify.Identity.Infrastructure.Persistence;
using Errify.Learning.Application.Models;
using Errify.Learning.Contracts;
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
[Trait("Invariant", "INV-18")]
public sealed class ErrorAnalysisOutboxFlowTests : IClassFixture<PostgresContainerFixture>, IAsyncLifetime
{
    private const string TestJwtIssuer = "Errify.IntegrationTests";
    private const string TestJwtAudience = "Errify.Clients";
    private const string TestJwtSigningKey = "errify-super-secure-integration-test-signing-key-2026";

    private static readonly JsonSerializerOptions WebJsonOptions = new(JsonSerializerDefaults.Web);

    private readonly PostgresContainerFixture _postgres;
    private WebApplicationFactory<Program>? _factory;

    public ErrorAnalysisOutboxFlowTests(PostgresContainerFixture postgres)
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
    public async Task EndToEnd_SubmitWrongAnswers_OutboxProcessor_IdempotentInbox_GetMyErrorAnalysisSorted()
    {
        // Unauthenticated GET /api/v1/error-analysis/me must return 401
        using (HttpClient anonymous = _factory!.CreateClient())
        {
            HttpResponseMessage unauthResp = await anonymous.GetAsync("/api/v1/error-analysis/me");
            unauthResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        // 1. Seed 2 questions with distinct ErrorPatternCodes
        using HttpClient adminClient = _factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateSignedJwt(Guid.NewGuid(), role: "Admin"));

        AdminQuestionDto qThirdPerson = await SeedQuestionAsync(
            adminClient,
            "She ___ to school every day.",
            ContentLevel.A1,
            "Ngôi thứ ba số ít dùng 'goes'.",
            [("goes", true), ("go", false)],
            ["THIRD_PERSON_S_MISSING"]);

        AdminQuestionDto qArticle = await SeedQuestionAsync(
            adminClient,
            "He bought ___ umbrella.",
            ContentLevel.A1,
            "Dùng 'an' trước âm nguyên âm.",
            [("an", true), ("a", false)],
            ["ARTICLE_A_AN_CONFUSION"]);

        var seededById = new Dictionary<Guid, AdminQuestionDto>
        {
            [qThirdPerson.Id] = qThirdPerson,
            [qArticle.Id] = qArticle
        };

        // 2. Register & Login Learner
        using HttpClient learnerClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = true
        });

        HttpResponseMessage regResp = await learnerClient.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { Email = "error.analysis.learner@errify.vn", Password = "StrongPassword123!" });
        regResp.StatusCode.Should().Be(HttpStatusCode.Created);

        HttpResponseMessage loginResp = await learnerClient.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { Email = "error.analysis.learner@errify.vn", Password = "StrongPassword123!" });
        loginResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // 3. Session 1: fail both questions (THIRD_PERSON_S_MISSING = 1, ARTICLE_A_AN_CONFUSION = 1)
        LearningSessionDto session1 = await StartSessionAsync(learnerClient, count: 2);
        foreach (SessionQuestionDto q in session1.Questions)
        {
            Guid wrongOpt = seededById[q.QuestionId].AnswerOptions.First(o => !o.IsCorrect).Id;
            await SubmitAnswerAsync(learnerClient, session1.SessionId, q.QuestionId, wrongOpt);
        }

        // 4. Session 2: fail THIRD_PERSON_S_MISSING once more (THIRD_PERSON_S_MISSING = 2)
        LearningSessionDto session2 = await StartSessionAsync(learnerClient, count: 2);
        Guid wrongThirdPersonOpt = qThirdPerson.AnswerOptions.First(o => !o.IsCorrect).Id;
        await SubmitAnswerAsync(learnerClient, session2.SessionId, qThirdPerson.Id, wrongThirdPersonOpt);

        // 5. Run OutboxProcessor to dispatch QuestionFailedIntegrationEvent -> IdempotentNotificationHandler (Inbox)
        OutboxProcessor processor = _factory.Services.GetRequiredService<OutboxProcessor>();
        int processedCount = await processor.ProcessBatchAsync(CancellationToken.None);
        processedCount.Should().BeGreaterThanOrEqualTo(3);

        // 6. Verify Inbox Idempotency (INV-18): re-publishing a processed QuestionFailedIntegrationEvent must NOT double count
        QuestionFailedIntegrationEvent? publishedFailedEvent;
        using (IServiceScope verifyScope = _factory.Services.CreateScope())
        {
            OutboxDbContext outboxDb = verifyScope.ServiceProvider.GetRequiredService<OutboxDbContext>();
            List<InboxMessage> inboxEntries = await outboxDb.InboxMessages
                .Where(i => i.HandlerName.Contains("QuestionFailedIntegrationEventHandler"))
                .ToListAsync();

            inboxEntries.Should().HaveCount(3);

            OutboxMessage firstFailedOutbox = await outboxDb.OutboxMessages
                .FirstAsync(m => m.Type.Contains("QuestionFailedIntegrationEvent"));
            publishedFailedEvent = JsonSerializer.Deserialize<QuestionFailedIntegrationEvent>(firstFailedOutbox.Content);
            publishedFailedEvent.Should().NotBeNull();

            IDispatcher dispatcher = verifyScope.ServiceProvider.GetRequiredService<IDispatcher>();
            await dispatcher.PublishAsync(publishedFailedEvent!, CancellationToken.None);
        }

        // 7. Call GET /api/v1/error-analysis/me -> verify sorted descending by FailedCount
        HttpResponseMessage analysisResp = await learnerClient.GetAsync("/api/v1/error-analysis/me");
        analysisResp.StatusCode.Should().Be(HttpStatusCode.OK);

        List<UserErrorSummaryDto>? summaries =
            await analysisResp.Content.ReadFromJsonAsync<List<UserErrorSummaryDto>>(WebJsonOptions);
        summaries.Should().NotBeNull();
        ArgumentNullException.ThrowIfNull(summaries);
        summaries.Should().HaveCount(2);

        summaries[0].ErrorPatternCode.Should().Be("THIRD_PERSON_S_MISSING");
        summaries[0].FailedCount.Should().Be(2);
        summaries[0].NameVi.Should().NotBeNullOrWhiteSpace();
        summaries[0].NameEn.Should().NotBeNullOrWhiteSpace();

        summaries[1].ErrorPatternCode.Should().Be("ARTICLE_A_AN_CONFUSION");
        summaries[1].FailedCount.Should().Be(1);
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

    private static async Task<LearningSessionDto> StartSessionAsync(HttpClient learnerClient, int count)
    {
        HttpResponseMessage response = await learnerClient.PostAsJsonAsync(
            "/api/v1/learning/sessions",
            new { QuestionCount = count, ContentLevel = "A1" });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<LearningSessionDto>(WebJsonOptions))!;
    }

    private static async Task SubmitAnswerAsync(
        HttpClient learnerClient,
        Guid sessionId,
        Guid questionId,
        Guid answerOptionId)
    {
        HttpResponseMessage response = await learnerClient.PostAsJsonAsync(
            $"/api/v1/learning/sessions/{sessionId}/questions/{questionId}/submit",
            new { AnswerOptionId = answerOptionId });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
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
