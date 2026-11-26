using System.Net;
using System.Text;
using System.Text.Json;
using Errify.AIIntegration.Infrastructure;
using Errify.AIIntegration.Infrastructure.AI;
using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Contracts;
using Errify.QuestionBank.Infrastructure;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Errify.Tests.Unit.AIIntegration;

[Trait("Category", "Unit")]
public sealed class OpenAiQuestionGeneratorTests
{
    [Fact]
    public async Task GenerateAsync_WhenHttp200WithValidStructuredJson_ShouldParseQuestionsCorrectly()
    {
        string structuredPayload = JsonSerializer.Serialize(new
        {
            questions = new[]
            {
                new
                {
                    content = "My colleague ___ to Hanoi twice this quarter.",
                    level = "B1",
                    explanationVi = "Có trạng từ 'twice this quarter' nên dùng thì hiện tại hoàn thành 'has traveled'.",
                    options = new[]
                    {
                        new { text = "has traveled", isCorrect = true },
                        new { text = "traveled", isCorrect = false },
                        new { text = "traveling", isCorrect = false }
                    }
                }
            }
        });

        string openAiEnvelope = JsonSerializer.Serialize(new
        {
            choices = new[]
            {
                new
                {
                    message = new
                    {
                        content = structuredPayload
                    }
                }
            }
        });

        Func<HttpRequestMessage, int, HttpResponseMessage> responder =
            Substitute.For<Func<HttpRequestMessage, int, HttpResponseMessage>>();
        responder.Invoke(Arg.Any<HttpRequestMessage>(), Arg.Any<int>())
            .Returns(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(openAiEnvelope, Encoding.UTF8, "application/json")
            });

        using var handler = new MockHttpMessageHandler(responder);
        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.openai.com/v1/")
        };

        var options = Options.Create(new AiIntegrationOptions
        {
            UseRealAi = true,
            Provider = "OpenAI",
            ApiKey = "sk-test-unit-key",
            Model = "gpt-4o-mini"
        });

        var generator = new OpenAiQuestionGenerator(
            httpClient,
            options,
            NullLogger<OpenAiQuestionGenerator>.Instance);

        var request = new AiQuestionGenerationContractRequest("PERFECT_VS_PAST_SIMPLE", "B1", 1, "Work");
        IReadOnlyList<AiGeneratedQuestionContract> result = await generator.GenerateAsync(request, CancellationToken.None);

        generator.ProviderName.Should().Be("OpenAI");
        handler.CallCount.Should().Be(1);
        handler.AuthorizationSchemes.Should().ContainSingle().Which.Should().Be("Bearer sk-test-unit-key");

        result.Should().ContainSingle();
        AiGeneratedQuestionContract q = result[0];
        q.Content.Should().Be("My colleague ___ to Hanoi twice this quarter.");
        q.ContentLevel.Should().Be("B1");
        q.ExplanationVi.Should().Contain("hiện tại hoàn thành");
        q.Options.Should().HaveCount(3);
        q.Options.Count(static o => o.IsCorrect).Should().Be(1);
        q.ErrorPatternCodes.Should().ContainSingle().Which.Should().Be("PERFECT_VS_PAST_SIMPLE");
    }

    [Fact]
    public async Task GenerateAsync_WhenHttp200WithMalformedJson_ShouldReturnDeterministicFallbackDrafts()
    {
        string openAiEnvelope = JsonSerializer.Serialize(new
        {
            choices = new[]
            {
                new
                {
                    message = new
                    {
                        content = "not valid json {{{{"
                    }
                }
            }
        });

        Func<HttpRequestMessage, int, HttpResponseMessage> responder =
            Substitute.For<Func<HttpRequestMessage, int, HttpResponseMessage>>();
        responder.Invoke(Arg.Any<HttpRequestMessage>(), Arg.Any<int>())
            .Returns(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(openAiEnvelope, Encoding.UTF8, "application/json")
            });

        using var handler = new MockHttpMessageHandler(handler: responder);
        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.openai.com/v1/")
        };

        var generator = new OpenAiQuestionGenerator(
            httpClient,
            Options.Create(new AiIntegrationOptions { ApiKey = "sk-test-key" }),
            NullLogger<OpenAiQuestionGenerator>.Instance);

        var request = new AiQuestionGenerationContractRequest("ARTICLE_MISSING", "A2", 2, "Travel");
        IReadOnlyList<AiGeneratedQuestionContract> drafts = await generator.GenerateAsync(request, CancellationToken.None);

        drafts.Should().HaveCount(2);
        drafts.Should().OnlyContain(d =>
            d.ContentLevel == "A2" &&
            !string.IsNullOrWhiteSpace(d.Content) &&
            !string.IsNullOrWhiteSpace(d.ExplanationVi) &&
            d.Options.Count >= 3 &&
            d.Options.Count(static o => o.IsCorrect) == 1 &&
            d.ErrorPatternCodes.Contains("ARTICLE_MISSING"));
    }

    [Fact]
    public async Task GenerateAsync_WhenHttp500ThenHttp429ThenHttp200_ShouldRetryViaPollyAndSucceed()
    {
        string validEnvelope = JsonSerializer.Serialize(new
        {
            choices = new[]
            {
                new
                {
                    message = new
                    {
                        content = JsonSerializer.Serialize(new
                        {
                            questions = new[]
                            {
                                new
                                {
                                    content = "She ___ coffee every morning.",
                                    level = "A1",
                                    explanationVi = "Chủ ngữ số ít 'She' ở hiện tại đơn chia động từ thêm '-s'.",
                                    options = new[]
                                    {
                                        new { text = "drinks", isCorrect = true },
                                        new { text = "drink", isCorrect = false },
                                        new { text = "drinking", isCorrect = false }
                                    }
                                }
                            }
                        })
                    }
                }
            }
        });

        Func<HttpRequestMessage, int, HttpResponseMessage> responder =
            Substitute.For<Func<HttpRequestMessage, int, HttpResponseMessage>>();
        responder.Invoke(Arg.Any<HttpRequestMessage>(), Arg.Any<int>())
            .Returns(callInfo =>
            {
                int attempt = callInfo.ArgAt<int>(1);
                return attempt switch
                {
                    1 => new HttpResponseMessage(HttpStatusCode.InternalServerError),
                    2 => new HttpResponseMessage((HttpStatusCode)429),
                    _ => new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(validEnvelope, Encoding.UTF8, "application/json")
                    }
                };
            });

        using var mockHandler = new MockHttpMessageHandler(responder);

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AiOptions:UseRealAi"] = "true",
                ["AiOptions:ApiKey"] = "sk-resilience-test",
                ["AiOptions:BaseUrl"] = "https://api.openai.com/v1/",
                ["AiOptions:MaxRetries"] = "3",
                ["AiOptions:RetryBaseDelayMs"] = "1",
                ["AiOptions:TimeoutSeconds"] = "5"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAIIntegrationModule(configuration);
        services.ConfigureAll<HttpClientFactoryOptions>(options =>
        {
            options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = mockHandler);
        });

        await using ServiceProvider provider = services.BuildServiceProvider();
        IAiQuestionGeneratorContract generator = provider.GetRequiredService<IAiQuestionGeneratorContract>();

        IReadOnlyList<AiGeneratedQuestionContract> result = await generator.GenerateAsync(
            new AiQuestionGenerationContractRequest("THIRD_PERSON_S_MISSING", "A1", 1),
            CancellationToken.None);

        mockHandler.CallCount.Should().Be(3);
        result.Should().ContainSingle(q => q.Content == "She ___ coffee every morning.");
    }

    [Fact]
    public async Task GenerateAsync_WhenPersistentHttp500_ShouldExhaustPollyRetriesAndThrow()
    {
        Func<HttpRequestMessage, int, HttpResponseMessage> responder =
            Substitute.For<Func<HttpRequestMessage, int, HttpResponseMessage>>();
        responder.Invoke(Arg.Any<HttpRequestMessage>(), Arg.Any<int>())
            .Returns(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        using var mockHandler = new MockHttpMessageHandler(responder);

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AiOptions:UseRealAi"] = "true",
                ["AiOptions:ApiKey"] = "sk-resilience-fail",
                ["AiOptions:BaseUrl"] = "https://api.openai.com/v1/",
                ["AiOptions:MaxRetries"] = "2",
                ["AiOptions:RetryBaseDelayMs"] = "1",
                ["AiOptions:TimeoutSeconds"] = "5"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAIIntegrationModule(configuration);
        services.ConfigureAll<HttpClientFactoryOptions>(options =>
        {
            options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = mockHandler);
        });

        await using ServiceProvider provider = services.BuildServiceProvider();
        IAiQuestionGeneratorContract generator = provider.GetRequiredService<IAiQuestionGeneratorContract>();

        Func<Task> act = () => generator.GenerateAsync(
            new AiQuestionGenerationContractRequest("THIRD_PERSON_S_MISSING", "A1", 1),
            CancellationToken.None);

        await act.Should().ThrowAsync<HttpRequestException>();
        mockHandler.CallCount.Should().Be(3);
    }

    [Theory]
    [InlineData(false, "FakeAiProvider")]
    [InlineData(true, "OpenAI")]
    public async Task DependencyInjection_UseRealAiFlag_ShouldSwitchBetweenFakeAndOpenAiGenerator(
        bool useRealAi,
        string expectedProviderName)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AiOptions:UseRealAi"] = useRealAi.ToString(),
                ["AiOptions:Provider"] = "OpenAI",
                ["AiOptions:ApiKey"] = "sk-switch-test"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAIIntegrationModule(configuration);
        services.AddQuestionBankModule("Host=localhost;Database=errify;Username=errify;Password=errify", useRealAi);

        await using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();
        IAiQuestionGenerator generator = scope.ServiceProvider.GetRequiredService<IAiQuestionGenerator>();

        generator.ProviderName.Should().Be(expectedProviderName);
    }

    private sealed class MockHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, int, HttpResponseMessage> _responder;

        public MockHttpMessageHandler(Func<HttpRequestMessage, int, HttpResponseMessage> handler)
        {
            _responder = handler;
        }

        public int CallCount { get; private set; }

        public List<string> AuthorizationSchemes { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            if (request.Headers.Authorization is not null)
            {
                AuthorizationSchemes.Add($"{request.Headers.Authorization.Scheme} {request.Headers.Authorization.Parameter}");
            }

            return Task.FromResult(_responder(request, CallCount));
        }
    }
}
