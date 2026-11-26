using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Errify.Api.Infrastructure.Outbox;
using Errify.Identity.Infrastructure.Persistence;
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
public sealed class QuestionBankAdminTests : IClassFixture<PostgresContainerFixture>, IAsyncLifetime
{
    private const string TestJwtIssuer = "Errify.IntegrationTests";
    private const string TestJwtAudience = "Errify.Clients";
    private const string TestJwtSigningKey = "errify-super-secure-integration-test-signing-key-2026";

    private static readonly JsonSerializerOptions WebJsonOptions = new(JsonSerializerDefaults.Web);

    private readonly PostgresContainerFixture _postgres;
    private WebApplicationFactory<Program>? _factory;

    public QuestionBankAdminTests(PostgresContainerFixture postgres)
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
        OutboxDbContext outboxDb = scope.ServiceProvider.GetRequiredService<OutboxDbContext>();
        IdentityDbContext identityDb = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        UserProfileDbContext userProfileDb = scope.ServiceProvider.GetRequiredService<UserProfileDbContext>();
        QuestionBankDbContext questionBankDb = scope.ServiceProvider.GetRequiredService<QuestionBankDbContext>();

        await outboxDb.Database.MigrateAsync();
        await identityDb.Database.MigrateAsync();
        await userProfileDb.Database.MigrateAsync();
        await questionBankDb.Database.MigrateAsync();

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
    public async Task AdminQuestions_ShouldRequireAuthenticationAndAdminRole()
    {
        using HttpClient anonymousClient = _factory!.CreateClient();
        HttpResponseMessage unauthResp = await anonymousClient.GetAsync("/api/v1/admin/questions");
        unauthResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using HttpClient learnerClient = _factory.CreateClient();
        learnerClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateSignedJwt(Guid.NewGuid(), role: "Learner"));

        HttpResponseMessage forbiddenResp = await learnerClient.GetAsync("/api/v1/admin/questions");
        forbiddenResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task EndToEnd_AdminCreate_ImportIdempotent_AiGenerate_And_QueryFromPostgres()
    {
        using HttpClient adminClient = _factory!.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateSignedJwt(Guid.NewGuid(), role: "Admin"));

        // 1. Luồng 1: Create manual question -> 201 Created + persisted in PostgreSQL
        HttpResponseMessage createResp = await adminClient.PostAsJsonAsync(
            "/api/v1/admin/questions",
            new
            {
                Content = "She ___ in Hanoi since 2022.",
                ContentLevel = ContentLevel.B1,
                ExplanationVi = "Dùng thì hiện tại hoàn thành với 'since + mốc thời gian'.",
                AnswerOptions = new[]
                {
                    new { Text = "has lived", IsCorrect = true },
                    new { Text = "lived", IsCorrect = false },
                    new { Text = "lives", IsCorrect = false }
                },
                ErrorPatternCodes = new[] { "PERFECT_VS_PAST_SIMPLE" },
                ExternalKey = "manual-b1-001"
            });

        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        AdminQuestionDto? created = await createResp.Content.ReadFromJsonAsync<AdminQuestionDto>(WebJsonOptions);
        created.Should().NotBeNull();
        created!.Source.Should().Be(QuestionSource.Manual);
        created.AnswerOptions.Should().HaveCount(3);
        created.ErrorPatternCodes.Should().ContainSingle("PERFECT_VS_PAST_SIMPLE");

        // 2. Luồng 2: Import JSON & verify idempotent upsert on duplicate ExternalKey
        const string importJson = """
            {
              "questions": [
                {
                  "externalKey": "import-a2-001",
                  "content": "He bought ___ umbrella yesterday.",
                  "contentLevel": "A2",
                  "explanationVi": "Dùng 'an' trước âm nguyên âm /ʌ/ của umbrella.",
                  "answerOptions": [
                    { "text": "an", "isCorrect": true },
                    { "text": "a", "isCorrect": false }
                  ],
                  "errorPatternCodes": ["ARTICLE_A_AN_CONFUSION"]
                }
              ]
            }
            """;

        using var initialImportContent = new StringContent(importJson, Encoding.UTF8, "application/json");
        HttpResponseMessage importResp1 = await adminClient.PostAsync("/api/v1/admin/questions/import", initialImportContent);
        importResp1.StatusCode.Should().Be(HttpStatusCode.OK);
        ImportQuestionsResultDto? import1 = await importResp1.Content.ReadFromJsonAsync<ImportQuestionsResultDto>(WebJsonOptions);
        import1!.CreatedCount.Should().Be(1);
        import1.UpdatedCount.Should().Be(0);

        const string updatedImportJson = """
            [
              {
                "externalKey": "import-a2-001",
                "content": "He bought ___ old umbrella yesterday.",
                "contentLevel": "A2",
                "explanationVi": "Dùng 'an' trước âm nguyên âm của 'old'.",
                "answerOptions": [
                  { "text": "an", "isCorrect": true },
                  { "text": "a", "isCorrect": false },
                  { "text": "the", "isCorrect": false }
                ],
                "errorPatternCodes": ["ARTICLE_A_AN_CONFUSION", "ARTICLE_MISSING"]
              }
            ]
            """;

        using var secondImportContent = new StringContent(updatedImportJson, Encoding.UTF8, "application/json");
        HttpResponseMessage importResp2 = await adminClient.PostAsync("/api/v1/admin/questions/import", secondImportContent);
        importResp2.StatusCode.Should().Be(HttpStatusCode.OK);
        ImportQuestionsResultDto? import2 = await importResp2.Content.ReadFromJsonAsync<ImportQuestionsResultDto>(WebJsonOptions);
        import2!.CreatedCount.Should().Be(0);
        import2.UpdatedCount.Should().Be(1);
        import2.Questions[0].Id.Should().Be(import1.Questions[0].Id);
        import2.Questions[0].AnswerOptions.Should().HaveCount(3);

        // 3. Luồng 3: Fake AI generation -> 201 Created + persisted in PostgreSQL
        HttpResponseMessage generateResp = await adminClient.PostAsJsonAsync(
            "/api/v1/admin/questions/generate",
            new
            {
                ErrorPatternCode = "THIRD_PERSON_S_MISSING",
                ContentLevel = ContentLevel.A1,
                Count = 2,
                Topic = "Routine",
                Persist = true
            });

        generateResp.StatusCode.Should().Be(HttpStatusCode.Created);
        GenerateQuestionsResultDto? generated = await generateResp.Content.ReadFromJsonAsync<GenerateQuestionsResultDto>(WebJsonOptions);
        generated.Should().NotBeNull();
        generated!.Provider.Should().Be("FakeAiProvider");
        generated.Persisted.Should().BeTrue();
        generated.Questions.Should().HaveCount(2);

        // 4. Verify PostgreSQL persistence directly & via GET endpoints
        using (IServiceScope verifyScope = _factory.Services.CreateScope())
        {
            QuestionBankDbContext db = verifyScope.ServiceProvider.GetRequiredService<QuestionBankDbContext>();
            var allDbQuestions = await db.Questions.AsNoTracking().ToListAsync();
            allDbQuestions.Should().HaveCount(4);
        }

        HttpResponseMessage listResp = await adminClient.GetAsync("/api/v1/admin/questions");
        listResp.StatusCode.Should().Be(HttpStatusCode.OK);
        List<AdminQuestionDto>? listPayload = await listResp.Content.ReadFromJsonAsync<List<AdminQuestionDto>>(WebJsonOptions);
        listPayload.Should().HaveCount(4);

        HttpResponseMessage getByIdResp = await adminClient.GetAsync($"/api/v1/admin/questions/{created.Id}");
        getByIdResp.StatusCode.Should().Be(HttpStatusCode.OK);
        AdminQuestionDto? fetched = await getByIdResp.Content.ReadFromJsonAsync<AdminQuestionDto>(WebJsonOptions);
        fetched!.Id.Should().Be(created.Id);

        // 5. Domain violation returns 422 ProblemDetails
        HttpResponseMessage invalidResp = await adminClient.PostAsJsonAsync(
            "/api/v1/admin/questions",
            new
            {
                Content = "Bad question",
                ContentLevel = ContentLevel.A1,
                ExplanationVi = "Thiếu đáp án đúng",
                AnswerOptions = new[]
                {
                    new { Text = "opt1", IsCorrect = false },
                    new { Text = "opt2", IsCorrect = false }
                },
                ErrorPatternCodes = new[] { "ARTICLE_MISSING" }
            });

        invalidResp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        invalidResp.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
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
