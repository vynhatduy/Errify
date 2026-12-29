using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Usage;
using Errify.AIIntegration.Infrastructure.AI;
using Errify.AIIntegration.Infrastructure.Caching;
using Errify.AIIntegration.Infrastructure.Persistence;
using Errify.AIIntegration.Infrastructure.Security;
using Errify.QuestionBank.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;

namespace Errify.AIIntegration.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddAIIntegrationModule(
        this IServiceCollection services,
        IConfiguration configuration,
        string? postgresConnectionString = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.Configure<AiIntegrationOptions>(configuration.GetSection(AiIntegrationOptions.SectionName));
        services.PostConfigure<AiIntegrationOptions>(options =>
        {
            if (string.IsNullOrWhiteSpace(options.EncryptionKey) &&
                configuration["Jwt:SigningKey"] is { Length: > 0 } jwtKey)
            {
                options.EncryptionKey = jwtKey;
            }
        });
        services.TryAddSingleton(TimeProvider.System);

        AiIntegrationOptions snapshot = configuration
            .GetSection(AiIntegrationOptions.SectionName)
            .Get<AiIntegrationOptions>() ?? new AiIntegrationOptions();

        int timeoutSeconds = Math.Max(1, snapshot.TimeoutSeconds);
        int maxRetries = Math.Max(0, snapshot.MaxRetries);
        int baseDelayMs = Math.Max(1, snapshot.RetryBaseDelayMs);
        double failureRatio = Math.Clamp(snapshot.CircuitBreakerFailureRatio, 0.1, 1.0);
        int minThroughput = Math.Max(2, snapshot.CircuitBreakerMinimumThroughput);
        int breakSeconds = Math.Max(5, snapshot.CircuitBreakerBreakSeconds);

        if (!string.IsNullOrWhiteSpace(postgresConnectionString))
        {
            services.AddDbContext<AiIntegrationDbContext>((serviceProvider, options) =>
            {
                options.UseNpgsql(
                    postgresConnectionString,
                    npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", AiIntegrationDbContext.Schema));

                IEnumerable<IInterceptor> interceptors = serviceProvider.GetServices<SaveChangesInterceptor>();
                options.AddInterceptors(interceptors);
            });

            services.AddScoped<IAiSettingsRepository, AiSettingsRepository>();
            services.AddScoped<IAiUsageStore, AiUsageStore>();
            services.AddScoped<ITutorWorkspaceService, Tutor.TutorWorkspaceService>();
            services.AddScoped<IAiUsageGuard, AiUsageGuard>();
            services.AddScoped<IAiUsageRecorder, AiUsageRecorder>();
        }

        services.AddScoped<IAiCallContext, AiCallContext>();
        services.AddScoped<IAiUsageCapture, AiUsageCapture>();

        bool redisEnabled = configuration.GetValue<bool?>("Redis:Enabled") ?? true;
        string? redisConnectionString = configuration.GetConnectionString("Redis");
        if (redisEnabled && !string.IsNullOrWhiteSpace(redisConnectionString))
        {
            string normalizedRedis = RedisConnectionStringParser.Normalize(redisConnectionString);
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = normalizedRedis;
                options.InstanceName = "errify:";
            });
        }
        else
        {
            services.AddDistributedMemoryCache();
        }

        services.AddSingleton<IAiSecretProtector>(sp => new AesGcmAiSecretProtector(
            sp.GetRequiredService<IOptions<AiIntegrationOptions>>(),
            sp.GetService<IConfiguration>()));
        services.AddSingleton<IAiRuntimeSettingsProvider, CachedAiRuntimeSettingsProvider>();

        services.AddHttpClient<IAiProviderDiagnosticClient, OpenAiProviderDiagnosticClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 10, 60));
        }).ConfigurePrimaryHttpMessageHandler(static () => OutboundUrlGuard.CreateSafeSocketsHttpHandler());

        services.AddHttpClient<OpenAiQuestionGenerator>(ConfigureBaseAddress)
            .ConfigurePrimaryHttpMessageHandler(static () => OutboundUrlGuard.CreateSafeSocketsHttpHandler())
            .AddResilienceHandler("openai-question-generator", builder =>
            {
                ConfigureResilience(builder, maxRetries, baseDelayMs, failureRatio, minThroughput, timeoutSeconds, breakSeconds);
            });

        services.AddHttpClient<OpenAiAudioGenerator>(ConfigureBaseAddress)
            .ConfigurePrimaryHttpMessageHandler(static () => OutboundUrlGuard.CreateSafeSocketsHttpHandler())
            .AddResilienceHandler("openai-audio-generator", builder =>
            {
                ConfigureResilience(builder, maxRetries, baseDelayMs, failureRatio, minThroughput, timeoutSeconds, breakSeconds);
            });

        services.AddHttpClient<OpenAiTutorStreamingClient>(ConfigureBaseAddress)
            .ConfigurePrimaryHttpMessageHandler(static () => OutboundUrlGuard.CreateSafeSocketsHttpHandler())
            .AddResilienceHandler("openai-tutor-streaming", builder =>
            {
                builder.AddTimeout(TimeSpan.FromSeconds(Math.Max(90, timeoutSeconds)));
            });

        services.AddHttpClient<OpenAiSpeechToTextGenerator>(ConfigureBaseAddress)
            .ConfigurePrimaryHttpMessageHandler(static () => OutboundUrlGuard.CreateSafeSocketsHttpHandler())
            .AddResilienceHandler("openai-stt-generator", builder =>
            {
                ConfigureResilience(builder, maxRetries, baseDelayMs, failureRatio, minThroughput, timeoutSeconds, breakSeconds);
            });

        services.AddScoped<FakeAiAudioGenerator>();
        services.AddScoped<FakeAiTutorStreamingClient>();
        services.AddScoped<FakeAiSpeechToTextGenerator>();

        services.AddScoped<DynamicAiAudioGenerator>();
        services.AddScoped<IAiAudioGenerator>(serviceProvider =>
        {
            IOptions<AiIntegrationOptions> options = serviceProvider.GetRequiredService<IOptions<AiIntegrationOptions>>();
            IAiAudioGenerator metered = new MeteredAiAudioGenerator(
                serviceProvider.GetRequiredService<DynamicAiAudioGenerator>(),
                serviceProvider.GetRequiredService<IAiRuntimeSettingsProvider>(),
                serviceProvider.GetService<IAiUsageGuard>(),
                serviceProvider.GetService<IAiUsageRecorder>());

            return new CachedAiAudioGenerator(
                metered,
                serviceProvider.GetRequiredService<IDistributedCache>(),
                options,
                serviceProvider.GetRequiredService<ILogger<CachedAiAudioGenerator>>(),
                serviceProvider.GetRequiredService<IAiRuntimeSettingsProvider>());
        });

        services.AddScoped<DynamicAiQuestionGenerator>();
        services.AddScoped<IAiQuestionGeneratorContract>(serviceProvider => new MeteredAiQuestionGenerator(
            serviceProvider.GetRequiredService<DynamicAiQuestionGenerator>(),
            serviceProvider.GetRequiredService<IAiRuntimeSettingsProvider>(),
            serviceProvider.GetService<IAiUsageGuard>(),
            serviceProvider.GetRequiredService<IAiUsageCapture>(),
            serviceProvider.GetService<IAiUsageRecorder>()));

        services.AddScoped<DynamicAiTutorStreamingClient>();
        services.AddScoped<IAiTutorStreamingClient>(serviceProvider => new MeteredAiTutorStreamingClient(
            serviceProvider.GetRequiredService<DynamicAiTutorStreamingClient>(),
            serviceProvider.GetRequiredService<IAiRuntimeSettingsProvider>(),
            serviceProvider.GetRequiredService<IAiUsageCapture>(),
            serviceProvider.GetService<IAiUsageRecorder>()));

        services.AddScoped<DynamicAiSpeechToTextGenerator>();
        services.AddScoped<IAiSpeechToTextGenerator>(serviceProvider => new MeteredAiSpeechToTextGenerator(
            serviceProvider.GetRequiredService<DynamicAiSpeechToTextGenerator>(),
            serviceProvider.GetRequiredService<IAiRuntimeSettingsProvider>(),
            serviceProvider.GetService<IAiUsageGuard>(),
            serviceProvider.GetService<IAiUsageRecorder>()));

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
