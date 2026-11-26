using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Infrastructure.AI;
using Errify.QuestionBank.Contracts;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;

namespace Errify.AIIntegration.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddAIIntegrationModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.Configure<AiIntegrationOptions>(configuration.GetSection(AiIntegrationOptions.SectionName));

        AiIntegrationOptions snapshot = configuration
            .GetSection(AiIntegrationOptions.SectionName)
            .Get<AiIntegrationOptions>() ?? new AiIntegrationOptions();

        int timeoutSeconds = Math.Max(1, snapshot.TimeoutSeconds);
        int maxRetries = Math.Max(0, snapshot.MaxRetries);
        int baseDelayMs = Math.Max(1, snapshot.RetryBaseDelayMs);
        double failureRatio = Math.Clamp(snapshot.CircuitBreakerFailureRatio, 0.1, 1.0);
        int minThroughput = Math.Max(2, snapshot.CircuitBreakerMinimumThroughput);
        int breakSeconds = Math.Max(5, snapshot.CircuitBreakerBreakSeconds);

        string? redisConnectionString = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redisConnectionString))
        {
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redisConnectionString;
                options.InstanceName = "errify:";
            });
        }
        else
        {
            services.AddDistributedMemoryCache();
        }

        services.AddHttpClient<IAiQuestionGeneratorContract, OpenAiQuestionGenerator>(ConfigureBaseAddress)
            .AddResilienceHandler("openai-question-generator", builder =>
            {
                ConfigureResilience(builder, maxRetries, baseDelayMs, failureRatio, minThroughput, timeoutSeconds, breakSeconds);
            });

        services.AddHttpClient<OpenAiAudioGenerator>(ConfigureBaseAddress)
            .AddResilienceHandler("openai-audio-generator", builder =>
            {
                ConfigureResilience(builder, maxRetries, baseDelayMs, failureRatio, minThroughput, timeoutSeconds, breakSeconds);
            });

        services.AddScoped<FakeAiAudioGenerator>();
        services.AddScoped<IAiAudioGenerator>(serviceProvider =>
        {
            IOptions<AiIntegrationOptions> options = serviceProvider.GetRequiredService<IOptions<AiIntegrationOptions>>();
            IAiAudioGenerator inner = options.Value.UseRealAi
                ? serviceProvider.GetRequiredService<OpenAiAudioGenerator>()
                : serviceProvider.GetRequiredService<FakeAiAudioGenerator>();

            return new CachedAiAudioGenerator(
                inner,
                serviceProvider.GetRequiredService<IDistributedCache>(),
                options,
                serviceProvider.GetRequiredService<ILogger<CachedAiAudioGenerator>>());
        });

        if (snapshot.UseRealAi)
        {
            services.AddHttpClient<IAiTutorStreamingClient, OpenAiTutorStreamingClient>(ConfigureBaseAddress)
                .AddResilienceHandler("openai-tutor-streaming", builder =>
                {
                    builder.AddTimeout(TimeSpan.FromSeconds(Math.Max(30, timeoutSeconds)));
                });

            services.AddHttpClient<IAiSpeechToTextGenerator, OpenAiSpeechToTextGenerator>(ConfigureBaseAddress)
                .AddResilienceHandler("openai-stt-generator", builder =>
                {
                    ConfigureResilience(builder, maxRetries, baseDelayMs, failureRatio, minThroughput, timeoutSeconds, breakSeconds);
                });
        }
        else
        {
            services.AddScoped<IAiTutorStreamingClient, FakeAiTutorStreamingClient>();
            services.AddScoped<IAiSpeechToTextGenerator, FakeAiSpeechToTextGenerator>();
        }

        return services;
    }

    private static void ConfigureBaseAddress(IServiceProvider serviceProvider, HttpClient client)
    {
        AiIntegrationOptions currentOptions = serviceProvider
            .GetRequiredService<IOptions<AiIntegrationOptions>>()
            .Value;

        string baseUrl = string.IsNullOrWhiteSpace(currentOptions.BaseUrl)
            ? "https://api.openai.com/v1/"
            : currentOptions.BaseUrl.TrimEnd('/') + "/";

        client.BaseAddress = new Uri(baseUrl, UriKind.Absolute);
    }

    private static void ConfigureResilience(
        ResiliencePipelineBuilder<HttpResponseMessage> builder,
        int maxRetries,
        int baseDelayMs,
        double failureRatio,
        int minThroughput,
        int timeoutSeconds,
        int breakSeconds)
    {
        if (maxRetries > 0)
        {
            builder.AddRetry(new HttpRetryStrategyOptions
            {
                MaxRetryAttempts = maxRetries,
                Delay = TimeSpan.FromMilliseconds(baseDelayMs),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = false
            });
        }

        builder.AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
        {
            FailureRatio = failureRatio,
            MinimumThroughput = minThroughput,
            SamplingDuration = TimeSpan.FromSeconds(Math.Max(10, timeoutSeconds * 2)),
            BreakDuration = TimeSpan.FromSeconds(breakSeconds)
        });

        builder.AddTimeout(TimeSpan.FromSeconds(timeoutSeconds));
    }
}
