using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Audio;
using Errify.AIIntegration.Application.Queries.SynthesizeSpeech;
using Errify.AIIntegration.Infrastructure;
using Errify.AIIntegration.Infrastructure.AI;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;

namespace Errify.Tests.Unit.AIIntegration;

[Trait("Category", "Unit")]
public sealed class AiAudioTtsTests
{
    [Fact]
    public async Task CachedAiAudioGenerator_FirstCallMissesCacheAndCallsHttp_SecondCallHitsCacheWithoutCallingHttp()
    {
        byte[] expectedMp3 = [0xFF, 0xFB, 0x90, 0x64, 0x01, 0x02];
        int httpCallCount = 0;

        using var httpHandler = new AudioStubHttpMessageHandler((_, _) =>
        {
            httpCallCount++;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(expectedMp3)
            };
        });

        using var httpClient = new HttpClient(httpHandler)
        {
            BaseAddress = new Uri("https://api.openai.com/v1/")
        };

        var options = Options.Create(new AiIntegrationOptions
        {
            UseRealAi = true,
            ApiKey = "sk-audio-test",
            TtsModel = "tts-1",
            DefaultVoice = "alloy",
            AudioCacheTtlDays = 30
        });

        var innerGenerator = new OpenAiAudioGenerator(httpClient, options);

        var backingStore = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        DistributedCacheEntryOptions? capturedCacheOptions = null;

        IDistributedCache distributedCache = Substitute.For<IDistributedCache>();
        distributedCache.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                string key = callInfo.ArgAt<string>(0);
                return Task.FromResult(backingStore.TryGetValue(key, out byte[]? value) ? value : null);
            });
        distributedCache.SetAsync(
                Arg.Any<string>(),
                Arg.Any<byte[]>(),
                Arg.Do<DistributedCacheEntryOptions>(opts => capturedCacheOptions = opts),
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                backingStore[callInfo.ArgAt<string>(0)] = callInfo.ArgAt<byte[]>(1);
                return Task.CompletedTask;
            });

        var cachedGenerator = new CachedAiAudioGenerator(
            innerGenerator,
            distributedCache,
            options,
            NullLogger<CachedAiAudioGenerator>.Instance);

        byte[] firstResult = await cachedGenerator.GenerateAudioAsync("Hello Errify", "alloy", CancellationToken.None);
        byte[] secondResult = await cachedGenerator.GenerateAudioAsync("Hello Errify", "alloy", CancellationToken.None);

        firstResult.Should().Equal(expectedMp3);
        secondResult.Should().Equal(expectedMp3);
        httpCallCount.Should().Be(1);
        capturedCacheOptions.Should().NotBeNull();
        capturedCacheOptions!.AbsoluteExpirationRelativeToNow.Should().Be(TimeSpan.FromDays(30));

        await distributedCache.Received(2).GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await distributedCache.Received(1).SetAsync(
            Arg.Any<string>(),
            Arg.Any<byte[]>(),
            Arg.Any<DistributedCacheEntryOptions>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OpenAiAudioGenerator_WhenHttp500ThenHttp200_ShouldRetryViaPollyAndReturnMp3Bytes()
    {
        byte[] expectedMp3 = [0xFF, 0xFB, 0x90, 0x64, 0xAA, 0xBB];

        using var mockHandler = new AudioStubHttpMessageHandler((_, attempt) => attempt == 1
            ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
            : new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(expectedMp3)
            });

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AiOptions:UseRealAi"] = "true",
                ["AiOptions:ApiKey"] = "sk-tts-resilience",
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
        using IServiceScope scope = provider.CreateScope();
        IAiAudioGenerator audioGenerator = scope.ServiceProvider.GetRequiredService<IAiAudioGenerator>();

        byte[] bytes = await audioGenerator.GenerateAudioAsync("Practice makes progress.", "nova", CancellationToken.None);

        mockHandler.CallCount.Should().Be(2);
        bytes.Should().Equal(expectedMp3);
    }

    [Fact]
    public async Task AudioTtsEndpoint_ShouldReturnAudioMpegWithETag_AndReturn304NotModifiedWhenIfNoneMatchMatches()
    {
        const string issuer = "Errify.UnitTests";
        const string audience = "Errify.Clients";
        const string signingKey = "errify-super-secure-unit-test-signing-key-2026";

        byte[] mp3Bytes = [0xFF, 0xFB, 0x90, 0x64, 0x10, 0x20];
        string expectedKey = AudioKeyHasher.ComputeKey("Hello world", "alloy");
        string expectedEtag = $"\"{expectedKey}\"";

        IDispatcher mockDispatcher = Substitute.For<IDispatcher>();
        mockDispatcher.SendAsync(Arg.Any<SynthesizeSpeechQuery>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(Result.Success(new SynthesizedAudioDto(mp3Bytes, "audio/mpeg", expectedEtag))));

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

        HttpResponseMessage firstResp = await client.GetAsync("/api/v1/audio/tts?text=Hello+world&voice=alloy");
        firstResp.StatusCode.Should().Be(HttpStatusCode.OK);
        firstResp.Content.Headers.ContentType?.MediaType.Should().Be("audio/mpeg");
        firstResp.Headers.ETag?.Tag.Should().Be(expectedEtag);
        byte[] body = await firstResp.Content.ReadAsByteArrayAsync();
        body.Should().Equal(mp3Bytes);

        using var secondReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/audio/tts?text=Hello+world&voice=alloy");
        secondReq.Headers.IfNoneMatch.Add(new EntityTagHeaderValue(expectedEtag));

        HttpResponseMessage secondResp = await client.SendAsync(secondReq);
        secondResp.StatusCode.Should().Be(HttpStatusCode.NotModified);
        secondResp.Headers.ETag?.Tag.Should().Be(expectedEtag);
        (await secondResp.Content.ReadAsByteArrayAsync()).Should().BeEmpty();

        await mockDispatcher.Received(1).SendAsync(Arg.Any<SynthesizeSpeechQuery>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AudioTtsEndpoint_WhenTextIsEmpty_ShouldReturn400ProblemDetails()
    {
        const string issuer = "Errify.UnitTests";
        const string audience = "Errify.Clients";
        const string signingKey = "errify-super-secure-unit-test-signing-key-2026";

        await using WebApplicationFactory<Program> factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("Jwt:Issuer", issuer);
                builder.UseSetting("Jwt:Audience", audience);
                builder.UseSetting("Jwt:SigningKey", signingKey);
            });

        using HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateSignedJwt(Guid.NewGuid(), issuer, audience, signingKey));

        HttpResponseMessage response = await client.GetAsync("/api/v1/audio/tts?text=&voice=alloy");
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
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

    private sealed class AudioStubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, int, HttpResponseMessage> _responder;

        public AudioStubHttpMessageHandler(Func<HttpRequestMessage, int, HttpResponseMessage> responder)
        {
            _responder = responder;
        }

        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(_responder(request, CallCount));
        }
    }
}
