using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text;
using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Queries.StreamTutorChat;
using Errify.AIIntegration.Application.Tutor;
using Errify.AIIntegration.Infrastructure.AI;
using Errify.ErrorAnalysis.Contracts;
using Errify.QuestionBank.Contracts;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using Errify.UserProfile.Contracts;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;

namespace Errify.Tests.Unit.AIIntegration;

[Trait("Category", "Unit")]
public sealed class AiTutorStreamingTests
{
    [Fact]
    public void TutorPromptBuilder_WhenToneModeChangesFromGentleToStrict_ShouldAdaptPersonaAndIncludeAllContext()
    {
        var sessionId = Guid.NewGuid();
        IReadOnlyList<UserTopErrorContract> errorHistory =
        [
            new("THIRD_PERSON_S_MISSING", 4, DateTimeOffset.Parse("2026-11-26T10:00:00Z"))
        ];

        var gentleContext = new TutorPromptContext(
            sessionId,
            "She ___ to school every day.",
            "A1",
            ["THIRD_PERSON_S_MISSING"],
            errorHistory,
            "Gentle",
            "vi");

        var strictContext = gentleContext with { ToneMode = "Strict" };

        string gentlePrompt = TutorPromptBuilder.BuildSystemPrompt(gentleContext);
        string strictPrompt = TutorPromptBuilder.BuildSystemPrompt(strictContext);

        gentlePrompt.Should().NotBe(strictPrompt);
        gentlePrompt.Should().Contain("nhẹ nhàng");
        strictPrompt.Should().Contain("nghiêm khắc");

        foreach (string prompt in new[] { gentlePrompt, strictPrompt })
        {
            prompt.Should().Contain("She ___ to school every day.");
            prompt.Should().Contain("A1");
            prompt.Should().Contain("THIRD_PERSON_S_MISSING");
            prompt.Should().Contain("4");
            prompt.Should().Contain("Tiếng Việt");
        }
    }

    [Fact]
    public async Task StreamTutorChatQueryHandler_ShouldGatherContextFromThreeModulesAndStreamChunks()
    {
        var userId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        var questionId = Guid.NewGuid();

        IQuestionBankGateway questionGateway = Substitute.For<IQuestionBankGateway>();
        IErrorAnalysisGateway errorGateway = Substitute.For<IErrorAnalysisGateway>();
        IUserProfileGateway profileGateway = Substitute.For<IUserProfileGateway>();
        IAiTutorStreamingClient streamingClient = Substitute.For<IAiTutorStreamingClient>();

        questionGateway.GetTutorContextAsync(questionId, Arg.Any<CancellationToken>())
            .Returns(new QuestionTutorContextContract(
                questionId,
                "He ___ coffee every morning.",
                "A1",
                ["THIRD_PERSON_S_MISSING"]));

        errorGateway.GetTopErrorsAsync(userId, 5, Arg.Any<CancellationToken>())
            .Returns([new UserTopErrorContract("THIRD_PERSON_S_MISSING", 3, DateTimeOffset.Parse("2026-11-26T09:00:00Z"))]);

        profileGateway.GetTutorPreferencesAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new UserTutorPreferencesContract("Strict", "vi", "vi"));

        string? capturedSystemPrompt = null;
        streamingClient.StreamChatAsync(
                Arg.Do<string>(p => capturedSystemPrompt = p),
                "Tại sao mình chọn sai vậy?",
                Arg.Any<CancellationToken>())
            .Returns(_ => YieldChunksAsync("Bước 1: ", "Chú ý ngôi thứ ba số ít."));

        var handler = new StreamTutorChatQueryHandler(
            questionGateway,
            errorGateway,
            profileGateway,
            streamingClient);

        Result<TutorStreamResponse> result = await handler.HandleAsync(
            new StreamTutorChatQuery(userId, sessionId, questionId, "Tại sao mình chọn sai vậy?"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        capturedSystemPrompt.Should().NotBeNull();
        capturedSystemPrompt.Should().Contain("nghiêm khắc");
        capturedSystemPrompt.Should().Contain("He ___ coffee every morning.");
        capturedSystemPrompt.Should().Contain("THIRD_PERSON_S_MISSING");

        var chunks = new List<string>();
        await foreach (string chunk in result.Value.Chunks)
        {
            chunks.Add(chunk);
        }

        chunks.Should().Equal("Bước 1: ", "Chú ý ngôi thứ ba số ít.");

        await questionGateway.Received(1).GetTutorContextAsync(questionId, Arg.Any<CancellationToken>());
        await errorGateway.Received(1).GetTopErrorsAsync(userId, 5, Arg.Any<CancellationToken>());
        await profileGateway.Received(1).GetTutorPreferencesAsync(userId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OpenAiTutorStreamingClient_WhenSseStreamReturned_ShouldYieldDeltaChunks()
    {
        const string sseBody =
            "data: {\"choices\":[{\"delta\":{\"role\":\"assistant\"}}]}\n\n" +
            "data: {\"choices\":[{\"delta\":{\"content\":\"Xin \"}}]}\n\n" +
            "data: {\"choices\":[{\"delta\":{\"content\":\"chào!\"}}]}\n\n" +
            "data: [DONE]\n\n";

        string? capturedBody = null;
        string? capturedAuth = null;

        using var handler = new StreamingStubHttpMessageHandler(async request =>
        {
            capturedAuth = request.Headers.Authorization?.ToString();
            capturedBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync();

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(sseBody, Encoding.UTF8, "text/event-stream")
            };
        });

        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.openai.com/v1/")
        };

        var client = new OpenAiTutorStreamingClient(
            httpClient,
            Options.Create(new AiIntegrationOptions { ApiKey = "sk-stream-unit", Model = "gpt-4o-mini" }),
            NullLogger<OpenAiTutorStreamingClient>.Instance);

        var chunks = new List<string>();
        await foreach (string chunk in client.StreamChatAsync("System prompt", "Giải thích giúp mình"))
        {
            chunks.Add(chunk);
        }

        capturedAuth.Should().Be("Bearer sk-stream-unit");
        capturedBody.Should().Contain("\"stream\":true");
        chunks.Should().Equal("Xin ", "chào!");
    }

    [Fact]
    public async Task TutorChatEndpoint_ShouldStreamServerSentEventsFromMockedAsyncEnumerable()
    {
        const string issuer = "Errify.UnitTests";
        const string audience = "Errify.Clients";
        const string signingKey = "errify-super-secure-unit-test-signing-key-2026";

        IDispatcher mockDispatcher = Substitute.For<IDispatcher>();
        mockDispatcher.SendAsync(Arg.Any<StreamTutorChatQuery>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(
                Result.Success(new TutorStreamResponse("sys", YieldChunksAsync("Chào bạn, ", "hãy xem động từ này.")))));

        await using WebApplicationFactory<Program> factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("Jwt:Issuer", issuer);
                builder.UseSetting("Jwt:Audience", audience);
                builder.UseSetting("Jwt:SigningKey", signingKey);
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<IDispatcher>();
                    services.AddSingleton(mockDispatcher);
                });
            });

        using HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateSignedJwt(Guid.NewGuid(), issuer, audience, signingKey));

        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/tutor/chat",
            new
            {
                SessionId = Guid.NewGuid(),
                QuestionId = Guid.NewGuid(),
                Message = "Giải thích giúp mình câu này"
            });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Be("text/event-stream");

        string body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("data: Chào bạn, ");
        body.Should().Contain("data: hãy xem động từ này.");
        body.Should().Contain("data: [DONE]");
    }

    private static async IAsyncEnumerable<string> YieldChunksAsync(
        params string[] items)
    {
        foreach (string item in items)
        {
            await Task.Yield();
            yield return item;
        }
    }

    private static string CreateSignedJwt(Guid userId, string issuer, string audience, string signingKey)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims:
            [
                new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
                new Claim("role", "Learner")
            ],
            notBefore: TimeProvider.System.GetUtcNow().UtcDateTime.AddMinutes(-5),
            expires: TimeProvider.System.GetUtcNow().UtcDateTime.AddHours(1),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private sealed class StreamingStubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _responder;

        public StreamingStubHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder)
        {
            _responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return _responder(request);
        }
    }
}
