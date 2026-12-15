using System.Net;
using System.Text;
using System.Text.Json;
using Errify.AIIntegration.Application.Models;
using Errify.AIIntegration.Infrastructure.AI;
using Errify.QuestionBank.Contracts;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Errify.Tests.Unit.AIIntegration;

[Trait("Category", "Unit")]
public sealed class OpenAiParameterCompatibilityTests
{
    [Fact]
    public async Task TestConnectionAsync_WithGpt6Model_ShouldSendMaxCompletionTokensAndOmitTemperature()
    {
        var capturedPayloads = new List<string>();
        using var handler = new StubHandler(async (req, ct) =>
        {
            string body = await req.Content!.ReadAsStringAsync(ct);
            capturedPayloads.Add(body);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "{\"choices\":[{\"message\":{\"content\":\"OK\"}}]}",
                    Encoding.UTF8,
                    "application/json")
            };
        });

        using var httpClient = new HttpClient(handler);
        var client = new OpenAiProviderDiagnosticClient(
            httpClient,
            TimeProvider.System,
            NullLogger<OpenAiProviderDiagnosticClient>.Instance);

        AiConnectionTestResultDto result = await client.TestConnectionAsync(
            "OpenAI",
            "https://api.openai.com/v1/",
            "sk-test-key",
            "gpt-6-luna",
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.SampleReply.Should().Be("OK");
        capturedPayloads.Should().HaveCount(1);

        using JsonDocument doc = JsonDocument.Parse(capturedPayloads[0]);
        doc.RootElement.TryGetProperty("max_completion_tokens", out JsonElement mct).Should().BeTrue();
        mct.GetInt32().Should().Be(512);
        doc.RootElement.TryGetProperty("max_tokens", out _).Should().BeFalse();
        doc.RootElement.TryGetProperty("temperature", out _).Should().BeFalse();
    }

    [Fact]
    public async Task TestConnectionAsync_WhenModelRejectsMaxTokensAndTemperature_ShouldRetryAndSucceed()
    {
        var capturedPayloads = new List<string>();
        using var handler = new StubHandler(async (req, ct) =>
        {
            string body = await req.Content!.ReadAsStringAsync(ct);
            capturedPayloads.Add(body);

            if (capturedPayloads.Count == 1)
            {
                return new HttpResponseMessage(HttpStatusCode.BadRequest)
                {
                    Content = new StringContent(
                        "{\"error\":{\"message\":\"Unsupported parameter: 'max_tokens' is not supported with this model. Use 'max_completion_tokens' instead.\"}}",
                        Encoding.UTF8,
                        "application/json")
                };
            }

            if (capturedPayloads.Count == 2)
            {
                return new HttpResponseMessage(HttpStatusCode.BadRequest)
                {
                    Content = new StringContent(
                        "{\"error\":{\"message\":\"Unsupported value: 'temperature' does not support 0.3 with this model. Only the default (1) value is supported.\"}}",
                        Encoding.UTF8,
                        "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "{\"choices\":[{\"message\":{\"content\":\"OK\"}}]}",
                    Encoding.UTF8,
                    "application/json")
            };
        });

        using var httpClient = new HttpClient(handler);
        var client = new OpenAiProviderDiagnosticClient(
            httpClient,
            TimeProvider.System,
            NullLogger<OpenAiProviderDiagnosticClient>.Instance);

        AiConnectionTestResultDto result = await client.TestConnectionAsync(
            "OpenAI",
            "https://api.openai.com/v1/",
            "sk-test-key",
            "custom-reasoning-model",
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.SampleReply.Should().Be("OK");
        capturedPayloads.Should().HaveCount(3);

        using JsonDocument first = JsonDocument.Parse(capturedPayloads[0]);
        first.RootElement.TryGetProperty("max_tokens", out _).Should().BeTrue();
        first.RootElement.TryGetProperty("temperature", out _).Should().BeTrue();

        using JsonDocument third = JsonDocument.Parse(capturedPayloads[2]);
        third.RootElement.TryGetProperty("max_completion_tokens", out _).Should().BeTrue();
        third.RootElement.TryGetProperty("max_tokens", out _).Should().BeFalse();
        third.RootElement.TryGetProperty("temperature", out _).Should().BeFalse();
    }

    [Fact]
    public async Task OpenAiTutorStreamingClient_WhenModelRejectsMaxTokens_ShouldRetryWithMaxCompletionTokensAndStream()
    {
        var capturedPayloads = new List<string>();
        using var handler = new StubHandler(async (req, ct) =>
        {
            string body = await req.Content!.ReadAsStringAsync(ct);
            capturedPayloads.Add(body);

            if (capturedPayloads.Count == 1)
            {
                return new HttpResponseMessage(HttpStatusCode.BadRequest)
                {
                    Content = new StringContent(
                        "{\"error\":{\"message\":\"Unsupported parameter: 'max_tokens' is not supported with this model. Use 'max_completion_tokens' instead.\"}}",
                        Encoding.UTF8,
                        "application/json")
                };
            }

            const string sse = "data: {\"choices\":[{\"delta\":{\"content\":\"Hello\"}}]}\n\ndata: [DONE]\n\n";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(sse, Encoding.UTF8, "text/event-stream")
            };
        });

        using var httpClient = new HttpClient(handler);
        var client = new OpenAiTutorStreamingClient(
            httpClient,
            Options.Create(new AiIntegrationOptions
            {
                UseRealAi = true,
                Provider = "OpenAI",
                BaseUrl = "https://api.openai.com/v1/",
                ApiKey = "sk-test-key",
                Model = "custom-model"
            }),
            NullLogger<OpenAiTutorStreamingClient>.Instance);

        var chunks = new List<string>();
        await foreach (string chunk in client.StreamChatAsync("system", "hello", CancellationToken.None))
        {
            chunks.Add(chunk);
        }

        chunks.Should().ContainSingle().Which.Should().Be("Hello");
        capturedPayloads.Should().HaveCount(2);

        using JsonDocument second = JsonDocument.Parse(capturedPayloads[1]);
        second.RootElement.TryGetProperty("max_completion_tokens", out JsonElement mct).Should().BeTrue();
        mct.GetInt32().Should().Be(1024);
        second.RootElement.TryGetProperty("max_tokens", out _).Should().BeFalse();
    }

    [Fact]
    public async Task OpenAiQuestionGenerator_WithGpt5Model_ShouldOmitTemperatureByDefault()
    {
        string? capturedPayload = null;
        using var handler = new StubHandler(async (req, ct) =>
        {
            capturedPayload = await req.Content!.ReadAsStringAsync(ct);

            const string responseJson = """
                {
                  "choices": [
                    {
                      "message": {
                        "content": "{\"questions\":[{\"sentenceText\":\"She go to school yesterday.\",\"correctSentence\":\"She went to school yesterday.\",\"explanation\":\"Use past simple went.\",\"hint\":\"Check the time marker yesterday.\",\"options\":[\"go\",\"went\",\"goes\",\"going\"]}]}"
                      }
                    }
                  ]
                }
                """;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(responseJson, Encoding.UTF8, "application/json")
            };
        });

        using var httpClient = new HttpClient(handler);
        var generator = new OpenAiQuestionGenerator(
            httpClient,
            Options.Create(new AiIntegrationOptions
            {
                UseRealAi = true,
                Provider = "OpenAI",
                BaseUrl = "https://api.openai.com/v1/",
                ApiKey = "sk-test-key",
                Model = "gpt-5-mini"
            }),
            NullLogger<OpenAiQuestionGenerator>.Instance);

        IReadOnlyList<AiGeneratedQuestionContract> result = await generator.GenerateAsync(
            new AiQuestionGenerationContractRequest("PAST_SIMPLE_VERB", "B1", 1, "Daily Routine"),
            CancellationToken.None);

        result.Should().NotBeEmpty();
        capturedPayload.Should().NotBeNull();

        using JsonDocument doc = JsonDocument.Parse(capturedPayload!);
        doc.RootElement.TryGetProperty("temperature", out _).Should().BeFalse();
    }

    [Fact]
    public async Task TestTtsAsync_WithRealtimeModelReturning404_ShouldIncludeRealtimeModelGuidance()
    {
        using var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent(
                "{\"error\":{\"message\":\"Invalid URL (POST /v1/audio/speech)\"}}",
                Encoding.UTF8,
                "application/json")
        }));

        using var httpClient = new HttpClient(handler);
        var client = new OpenAiProviderDiagnosticClient(
            httpClient,
            TimeProvider.System,
            NullLogger<OpenAiProviderDiagnosticClient>.Instance);

        AiTtsTestResultDto result = await client.TestTtsAsync(
            useRealAi: true,
            provider: "OpenAI",
            baseUrl: "https://api.openai.com/v1/",
            apiKey: "sk-test-key",
            ttsModel: "gpt-realtime-2.1-mini",
            voice: "nova",
            text: "Hello! Welcome to Errify.",
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("HTTP 404");
        result.ErrorMessage.Should().Contain("Realtime API");
        result.ErrorMessage.Should().Contain("gpt-4o-mini-tts");
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _responder;

        public StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        {
            _responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => _responder(request, cancellationToken);
    }
}
