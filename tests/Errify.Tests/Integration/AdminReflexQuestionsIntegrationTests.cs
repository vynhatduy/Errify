using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Errify.QuestionBank.Application.Models;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.IdentityModel.Tokens;

namespace Errify.Tests.Integration;

[Trait("Category", "Integration")]
public sealed class AdminReflexQuestionsIntegrationTests : IClassFixture<PostgresContainerFixture>, IAsyncLifetime
{
    private const string TestJwtIssuer = "Errify.IntegrationTests";
    private const string TestJwtAudience = "Errify.Clients";
    private const string TestJwtSigningKey = "errify-super-secure-integration-test-signing-key-2026";
    private static readonly JsonSerializerOptions WebJsonOptions = new(JsonSerializerDefaults.Web);

    private readonly PostgresContainerFixture _postgres;
    private WebApplicationFactory<Program>? _factory;

    public AdminReflexQuestionsIntegrationTests(PostgresContainerFixture postgres)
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
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }
    }

    [Fact]
    public async Task AdminReflexEndpoints_ShouldRequireAdminRole_AndSupportCrudAndBulkImport()
    {
        using HttpClient learnerClient = _factory!.CreateClient();
        learnerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwt(Guid.NewGuid(), "Learner"));
        HttpResponseMessage forbidden = await learnerClient.GetAsync("/api/v1/admin/reflex-questions");
        forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using HttpClient adminClient = _factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateJwt(Guid.NewGuid(), "Admin"));

        // Create
        HttpResponseMessage createResponse = await adminClient.PostAsJsonAsync(
            "/api/v1/admin/reflex-questions",
            new
            {
                sentenceTemplate = "He {0} to work <yesterday>",
                baseVerb = "drive",
                correctAnswer = "drove",
                signalTag = "yesterday",
                tenseGroup = "PastSimple",
                ruleVi = "yesterday → quá khứ bất quy tắc (drive → drove)",
                isIrregular = true
            });

        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        AdminReflexQuestionDto? created = await createResponse.Content.ReadFromJsonAsync<AdminReflexQuestionDto>(WebJsonOptions);
        created.Should().NotBeNull();
        created!.BaseVerb.Should().Be("drive");
        created.CorrectAnswer.Should().Be("drove");

        // List + filter
        HttpResponseMessage listResponse = await adminClient.GetAsync("/api/v1/admin/reflex-questions?signalTag=yesterday");
        listResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        AdminReflexQuestionPageDto? page = await listResponse.Content.ReadFromJsonAsync<AdminReflexQuestionPageDto>(WebJsonOptions);
        page.Should().NotBeNull();
        page!.Items.Should().Contain(q => q.Id == created.Id);

        // Update
        HttpResponseMessage updateResponse = await adminClient.PutAsJsonAsync(
            $"/api/v1/admin/reflex-questions/{created.Id}",
            new
            {
                sentenceTemplate = "He {0} home <yesterday>",
                baseVerb = "drive",
                correctAnswer = "drove",
                signalTag = "yesterday",
                tenseGroup = "PastSimple",
                ruleVi = "yesterday → drive → drove",
                isIrregular = true
            });

        updateResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        AdminReflexQuestionDto? updated = await updateResponse.Content.ReadFromJsonAsync<AdminReflexQuestionDto>(WebJsonOptions);
        updated!.SentenceTemplate.Should().Be("He {0} home <yesterday>");

        // Bulk import (2 valid across tenses + 1 invalid)
        string importJson = """
        [
          {
            "sentenceTemplate": "She {0} tea <every day>",
            "baseVerb": "drink",
            "correctAnswer": "drinks",
            "signalTag": "every day",
            "tenseGroup": "PresentSimple",
            "ruleVi": "every day + She → V-s",
            "isIrregular": false
          },
          {
            "sentenceTemplate": "Our team {0} the report <by tomorrow evening>",
            "baseVerb": "finish",
            "correctAnswer": "will have finished",
            "signalTag": "by tomorrow evening",
            "tenseGroup": "FuturePerfect",
            "ruleVi": "by tomorrow evening → will have + V-ed",
            "isIrregular": false
          },
          {
            "sentenceTemplate": "Missing placeholder",
            "baseVerb": "run",
            "correctAnswer": "ran",
            "signalTag": "yesterday",
            "tenseGroup": "PastSimple",
            "ruleVi": "yesterday → ran",
            "isIrregular": true
          }
        ]
        """;

        using var importContent = new StringContent(importJson, Encoding.UTF8, "application/json");
        HttpResponseMessage importResponse = await adminClient.PostAsync("/api/v1/admin/reflex-questions/import", importContent);
        importResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        ImportReflexQuestionsResultDto? importResult = await importResponse.Content.ReadFromJsonAsync<ImportReflexQuestionsResultDto>(WebJsonOptions);
        importResult.Should().NotBeNull();
        importResult!.ImportedCount.Should().Be(2);
        importResult.Errors.Should().HaveCount(1);
        importResult.Errors[0].Index.Should().Be(2);

        // Delete
        HttpResponseMessage deleteResponse = await adminClient.DeleteAsync($"/api/v1/admin/reflex-questions/{created.Id}");
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private static string CreateJwt(Guid userId, string role)
    {
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim("role", role),
            new Claim(ClaimTypes.Role, role)
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestJwtSigningKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: TestJwtIssuer,
            audience: TestJwtAudience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
