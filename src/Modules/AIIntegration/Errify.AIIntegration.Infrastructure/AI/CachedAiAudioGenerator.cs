using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Audio;
using Errify.AIIntegration.Application.Models;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Errify.AIIntegration.Infrastructure.AI;

/// <summary>
/// Decorator over IAiAudioGenerator caching synthesized audio bytes in IDistributedCache (Redis) for 30 days.
/// </summary>
public sealed class CachedAiAudioGenerator : IAiAudioGenerator
{
    private readonly IAiAudioGenerator _inner;
    private readonly IDistributedCache _cache;
    private readonly AiIntegrationOptions _options;
    private readonly ILogger<CachedAiAudioGenerator> _logger;
    private readonly IAiRuntimeSettingsProvider? _runtimeSettingsProvider;

    public CachedAiAudioGenerator(
        IAiAudioGenerator inner,
        IDistributedCache cache,
        IOptions<AiIntegrationOptions> options,
        ILogger<CachedAiAudioGenerator> logger,
        IAiRuntimeSettingsProvider? runtimeSettingsProvider = null)
    {
        _inner = inner;
        _cache = cache;
        _options = options.Value;
        _logger = logger;
        _runtimeSettingsProvider = runtimeSettingsProvider;
    }

    public async Task<byte[]> GenerateAudioAsync(
        string text,
        string voiceMode,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        EffectiveAiSettings? effective = _runtimeSettingsProvider is not null
            ? await _runtimeSettingsProvider.GetEffectiveSettingsAsync(cancellationToken).ConfigureAwait(false)
            : null;

        string cacheKey = effective is not null
            ? AudioKeyHasher.ComputeScopedKey(text, voiceMode, effective.UseRealAi, effective.Provider, effective.TtsModel)
            : AudioKeyHasher.ComputeKey(text, voiceMode);

        try
        {
            byte[]? cached = await _cache.GetAsync(cacheKey, cancellationToken).ConfigureAwait(false);
            if (cached is { Length: > 0 })
            {
                return cached;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Failed reading cached TTS audio for key {CacheKey}; generating fresh audio.", cacheKey);
        }

        byte[] generated = await _inner
            .GenerateAudioAsync(text, voiceMode, cancellationToken)
            .ConfigureAwait(false);

        if (generated.Length == 0)
        {
            return generated;
        }

        int ttlDays = Math.Max(1, _options.AudioCacheTtlDays);
        var entryOptions = new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(ttlDays)
        };

        try
        {
            await _cache
                .SetAsync(cacheKey, generated, entryOptions, cancellationToken)
                .ConfigureAwait(false);

            _logger.LogDebug("Cached synthesized TTS audio under key {CacheKey} for {TtlDays} days.", cacheKey, ttlDays);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Failed caching synthesized TTS audio under key {CacheKey}; returning generated audio.", cacheKey);
        }

        return generated;
    }
}
