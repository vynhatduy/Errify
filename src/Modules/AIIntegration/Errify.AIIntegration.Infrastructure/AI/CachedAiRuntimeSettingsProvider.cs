using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Models;
using Errify.AIIntegration.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Errify.AIIntegration.Infrastructure.AI;

public sealed class CachedAiRuntimeSettingsProvider : IAiRuntimeSettingsProvider
{
    private readonly IOptionsMonitor<AiIntegrationOptions> _optionsMonitor;
    private readonly IAiSecretProtector _secretProtector;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<CachedAiRuntimeSettingsProvider> _logger;
    private readonly SemaphoreSlim _loadLock = new(1, 1);

    private EffectiveAiSettings? _cached;

    public CachedAiRuntimeSettingsProvider(
        IOptionsMonitor<AiIntegrationOptions> optionsMonitor,
        IAiSecretProtector secretProtector,
        IServiceScopeFactory scopeFactory,
        ILogger<CachedAiRuntimeSettingsProvider> logger)
    {
        _optionsMonitor = optionsMonitor;
        _secretProtector = secretProtector;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public EffectiveAiSettings GetEnvironmentFallbackSettings()
    {
        AiIntegrationOptions opt = _optionsMonitor.CurrentValue;
        string provider = string.IsNullOrWhiteSpace(opt.Provider) ? "OpenAI" : opt.Provider.Trim();
        string baseUrl = SafeNormalizeBaseUrl(opt.BaseUrl);

        return new EffectiveAiSettings(
            opt.UseRealAi,
            provider,
            baseUrl,
            (opt.ApiKey ?? string.Empty).Trim(),
            string.IsNullOrWhiteSpace(opt.Model) ? "gpt-4o-mini" : opt.Model.Trim(),
            string.IsNullOrWhiteSpace(opt.TtsModel) ? "tts-1" : opt.TtsModel.Trim(),
            string.IsNullOrWhiteSpace(opt.SttModel) ? "whisper-1" : opt.SttModel.Trim(),
            string.IsNullOrWhiteSpace(opt.DefaultVoice) ? "alloy" : opt.DefaultVoice.Trim(),
            "Environment",
            null);
    }

    public EffectiveAiSettings GetCurrentSnapshot()
    {
        return Volatile.Read(ref _cached) ?? GetEnvironmentFallbackSettings();
    }

    public async Task<EffectiveAiSettings> GetEffectiveSettingsAsync(CancellationToken cancellationToken = default)
    {
        EffectiveAiSettings? cached = Volatile.Read(ref _cached);
        if (cached is not null)
        {
            return cached;
        }

        await _loadLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cached = Volatile.Read(ref _cached);
            if (cached is not null)
            {
                return cached;
            }

            EffectiveAiSettings env = GetEnvironmentFallbackSettings();

            try
            {
                await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
                IAiSettingsRepository? repository = scope.ServiceProvider.GetService<IAiSettingsRepository>();
                if (repository is not null)
                {
                    AiProviderConfiguration? saved = await repository.GetDefaultAsync(cancellationToken).ConfigureAwait(false);
                    if (saved is not null)
                    {
                        string? decryptedKey = _secretProtector.Decrypt(saved.EncryptedApiKey);
                        string effectiveKey = !string.IsNullOrWhiteSpace(decryptedKey)
                            ? decryptedKey
                            : env.ApiKey;

                        var fromDb = new EffectiveAiSettings(
                            saved.UseRealAi,
                            saved.Provider,
                            saved.BaseUrl,
                            effectiveKey,
                            saved.ChatModel,
                            saved.TtsModel,
                            saved.SttModel,
                            saved.DefaultVoice,
                            "Database",
                            saved.UpdatedAtUtc);

                        Volatile.Write(ref _cached, fromDb);
                        return fromDb;
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Could not load AI provider settings from database; falling back to environment defaults.");
                return env;
            }

            Volatile.Write(ref _cached, env);
            return env;
        }
        finally
        {
            _loadLock.Release();
        }
    }

    public void Invalidate()
    {
        Volatile.Write(ref _cached, null);
    }

    private static string SafeNormalizeBaseUrl(string? rawBaseUrl)
    {
        try
        {
            return AiProviderConfiguration.NormalizeAndValidateBaseUrl(rawBaseUrl);
        }
        catch
        {
            return "https://api.openai.com/v1/";
        }
    }
}
