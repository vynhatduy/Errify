using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Errify.Learning.Application.Models;
using Errify.Learning.Contracts;
using Errify.Learning.Infrastructure.Persistence;
using Errify.QuestionBank.Infrastructure.Persistence;
using Errify.QuestionBank.Infrastructure.Seed;
using Errify.SharedKernel.Outbox;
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
public sealed class ReflexLearningIntegrationTests : IClassFixture<PostgresContainerFixture>, IAsyncLifetime
{
    private const string TestJwtIssuer = "Errify.IntegrationTests";
    private const string TestJwtAudience = "Errify.Clients";
    private const string TestJwtSigningKey = "errify-super-secure-integration-test-signing-key-2026";
    private static readonly JsonSerializerOptions WebJsonOptions = new(JsonSerializerDefaults.Web);

    private readonly PostgresContainerFixture _postgres;
    private WebApplicationFactory<Program>? _factory;

    public ReflexLearningIntegrationTests(PostgresContainerFixture postgres)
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
                builder.UseSetting("Email:RequireEmailVerification", "false");
            });

        using HttpClient client = _factory.CreateClient();
        await client.GetAsync("/health");
        await _postgres.ResetDatabaseAsync();

        using IServiceScope scope = _factory.Services.CreateScope();
        var qbDb = scope.ServiceProvider.GetRequiredService<QuestionBankDbContext>();
        var seeder = new ReflexSignalSeeder(qbDb, TimeProvider.System);
        await seeder.SeedAsync();
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }
    }

    [Fact]
    public async Task ReflexFlow_ShouldHideAnswers_BlockOnWrong_AndEmitOutboxOnFirstFailure()
    {
        Guid userId = Guid.NewGuid();
        using HttpClient client = _factory!.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwt(userId));

        HttpResponseMessage startResponse = await client.PostAsJsonAsync(
            "/api/v1/learning/reflex-sessions",
            new { ClusterCount = 2, QuestionsPerCluster = 2 });

        startResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        string rawJson = await startResponse.Content.ReadAsStringAsync();
        rawJson.Should().NotContain("correctAnswer");
        rawJson.Should().NotContain("isCorrect");
        rawJson.Should().NotContain("explanationVi");

        ReflexSessionDto? session = JsonSerializer.Deserialize<ReflexSessionDto>(rawJson, WebJsonOptions);
        session.Should().NotBeNull();
        session!.TotalQuestions.Should().Be(16);
        session.Items.Should().HaveCount(16);
        session.Items!.Take(4).Should().AllSatisfy(static i => i.Phase.Should().Be("BlockedPast"));
        session.Items!.Skip(4).Take(4).Should().AllSatisfy(static i => i.Phase.Should().Be("BlockedPresent"));
        session.Items!.Skip(8).Take(8).Should().AllSatisfy(static i => i.Phase.Should().Be("Mixed"));

        Guid firstQuestionId = session.Clusters[0].Items[0].QuestionId;

        // Wrong first attempt -> blocked & outbox failure emitted
        HttpResponseMessage wrongRes = await client.PostAsJsonAsync(
            $"/api/v1/learning/reflex-sessions/{session.SessionId}/attempt",
            new { QuestionId = firstQuestionId, SubmittedText = "wrong-answer-xyz" });

        wrongRes.StatusCode.Should().Be(HttpStatusCode.OK);
        ReflexAttemptResultDto? wrongDto = await wrongRes.Content.ReadFromJsonAsync<ReflexAttemptResultDto>(WebJsonOptions);
        wrongDto.Should().NotBeNull();
        wrongDto!.IsCorrect.Should().BeFalse();
        wrongDto.IsUnlockedNext.Should().BeFalse();
        wrongDto.CorrectAnswer.Should().NotBeNullOrWhiteSpace();

        // Retry with the correct answer -> unlocked
        HttpResponseMessage rightRes = await client.PostAsJsonAsync(
            $"/api/v1/learning/reflex-sessions/{session.SessionId}/attempt",
            new { QuestionId = firstQuestionId, SubmittedText = wrongDto.CorrectAnswer });

        rightRes.StatusCode.Should().Be(HttpStatusCode.OK);
        ReflexAttemptResultDto? rightDto = await rightRes.Content.ReadFromJsonAsync<ReflexAttemptResultDto>(WebJsonOptions);
        rightDto!.IsCorrect.Should().BeTrue();
        rightDto.IsUnlockedNext.Should().BeTrue();

        using IServiceScope scope = _factory.Services.CreateScope();
        var learningDb = scope.ServiceProvider.GetRequiredService<LearningDbContext>();
        List<OutboxMessage> outbox = await learningDb.OutboxMessages.ToListAsync();
        outbox.Count(m => m.Type.Contains(nameof(QuestionFailedIntegrationEvent))).Should().Be(1);
    }

    private static string CreateJwt(Guid userId)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestJwtSigningKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: TestJwtIssuer,
            audience: TestJwtAudience,
            claims: [new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()), new Claim("role", "Learner")],
            expires: DateTime.UtcNow.AddMinutes(15),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
