using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Infrastructure;
using Errify.AIIntegration.Infrastructure.AI;
using Errify.AIIntegration.Infrastructure.Caching;
using FluentAssertions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Errify.Tests.Unit.AIIntegration;

[Trait("Category", "Unit")]
public sealed class RedisConnectionStringParserTests
{
    [Fact]
    public void Normalize_ShouldConvertRedissUriWithCredentialsToStackExchangeFormat()
    {
        string normalized = RedisConnectionStringParser.Normalize(
            "rediss://default:p%40ss%21word@clever-emu-12345.upstash.io:6379");

        normalized.Should().Contain("clever-emu-12345.upstash.io:6379");
        normalized.Should().Contain("user=default");
        normalized.Should().Contain("password=p@ss!word");
        normalized.Should().Contain("ssl=true");
        normalized.Should().Contain("abortConnect=false");
    }

    [Fact]
    public void Normalize_ShouldConvertPlainRedisUriWithDatabaseIndex()
    {
        string normalized = RedisConnectionStringParser.Normalize("redis://localhost:6380/2");

        normalized.Should().Contain("localhost:6380");
        normalized.Should().Contain("ssl=false");
        normalized.Should().Contain("defaultDatabase=2");
        normalized.Should().Contain("abortConnect=false");
    }

    [Fact]
    public void Normalize_ShouldPreserveKeyValueFormat_AndAppendAbortConnectWhenMissing()
    {
        string withMissingFlag = RedisConnectionStringParser.Normalize("redis:6379,password=secret");
        withMissingFlag.Should().Be("redis:6379,password=secret,abortConnect=false");

        string alreadyHasFlag = RedisConnectionStringParser.Normalize("redis:6379,password=secret,abortConnect=true");
        alreadyHasFlag.Should().Be("redis:6379,password=secret,abortConnect=true");
    }

    [Fact]
    public void Normalize_ShouldNotLeakPassword_WhenUriIsInvalid()
    {
        Action act = () => RedisConnectionStringParser.Normalize("rediss://default:super-secret-token@");

        act.Should().Throw<ArgumentException>()
            .Where(static ex => !ex.Message.Contains("super-secret-token", StringComparison.Ordinal));
    }

    [Fact]
    public async Task CachedAiAudioGenerator_ShouldFallbackToInnerGenerator_WhenCacheThrows()
    {
        IAiAudioGenerator inner = Substitute.For<IAiAudioGenerator>();
        byte[] expectedBytes = [1, 2, 3, 4];
        inner.GenerateAudioAsync("Hello world", "alloy", Arg.Any<CancellationToken>())
            .Returns(expectedBytes);

        IDistributedCache cache = Substitute.For<IDistributedCache>();
        cache.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new TimeoutException("Upstash timeout"));
        cache.SetAsync(
                Arg.Any<string>(),
                Arg.Any<byte[]>(),
                Arg.Any<DistributedCacheEntryOptions>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new TimeoutException("Upstash write timeout"));

        var generator = new CachedAiAudioGenerator(
            inner,
            cache,
            Options.Create(new AiIntegrationOptions { AudioCacheTtlDays = 30 }),
            NullLogger<CachedAiAudioGenerator>.Instance);

        byte[] result = await generator.GenerateAudioAsync("Hello world", "alloy");

        result.Should().Equal(expectedBytes);
        await inner.Received(1).GenerateAudioAsync("Hello world", "alloy", Arg.Any<CancellationToken>());
    }
}
