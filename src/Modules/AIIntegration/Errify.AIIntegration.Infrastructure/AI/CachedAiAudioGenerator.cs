using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Audio;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Errify.AIIntegration.Infrastructure.AI;

/// <summary>
/// Decorator over IAiAudioGenerator caching synthesized MP3 bytes in IDistributedCache (Redis) for 30 days.
/// </summary>
public sealed class CachedAiAudioGenerator : IAiAudioGenerator
{
    private readonly IAiAudioGenerator _inner;
    private readonly IDistributedCache _cache;
    private readonly AiIntegrationOptions _options;
    private readonly ILogger<CachedAiAudioGenerator> _logger;

    public CachedAiAudioGenerator(
        IAiAudioGenerator inner,
        IDistributedCache cache,
        IOptions<AiIntegrationOptions> options,
        ILogger<CachedAiAudioGenerator> logger)
    {
        _inner = inner;
        _cache = cache;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<byte[]> GenerateAudioAsync(
        string text,
        string voiceMode,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        string cacheKey = AudioKeyHasher.ComputeKey(text, voiceMode);
        byte[]? cached = await _cache.GetAsync(cacheKey, cancellationToken).ConfigureAwait(false);
        if (cached is { Length: > 0 })
        {
            return cached;
        }

        byte[] generated = await _inner
            .GenerateAudioAsync(text, voiceMode, cancellationToken)
            .ConfigureAwait(false);

        int ttlDays = Math.Max(1, _options.AudioCacheTtlDays);
        var entryOptions = new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(ttlDays)
        };

        await _cache
            .SetAsync(cacheKey, generated, entryOptions, cancellationToken)
            .ConfigureAwait(false);

        _logger.LogDebug("Cached synthesized TTS audio under key {CacheKey} for {TtlDays} days.", cacheKey, ttlDays);
        return generated;
    }
}
