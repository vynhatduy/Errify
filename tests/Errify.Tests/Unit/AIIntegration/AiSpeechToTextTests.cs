using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Commands.TranscribeSpeech;
using Errify.AIIntegration.Infrastructure;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;

namespace Errify.Tests.Unit.AIIntegration;

[Trait("Category", "Unit")]
public sealed class AiSpeechToTextTests
{
    [Fact]
    public async Task OpenAiSpeechToTextGenerator_WhenHttp500ThenHttp200_ShouldRetryViaPollyAndReturnTranscript()
    {
        using var mockHandler = new SttStubHttpMessageHandler((_, attempt) => attempt == 1
            ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
            : new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"text\":\"She walks to school every day.\"}", Encoding.UTF8, "application/json")
            });

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AiOptions:UseRealAi"] = "true",
                ["AiOptions:ApiKey"] = "sk-stt-test",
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
        IAiSpeechToTextGenerator sttGenerator = scope.ServiceProvider.GetRequiredService<IAiSpeechToTextGenerator>();

        using var audioStream = new MemoryStream([0x01, 0x02, 0x03, 0x04]);
        string transcript = await sttGenerator.TranscribeAsync(audioStream, "sample.webm", "en", CancellationToken.None);

        mockHandler.CallCount.Should().Be(2);
        transcript.Should().Be("She walks to school every day.");
    }

    [Fact]
    public async Task TranscribeSpeechCommandHandler_WithMockIFormFile_ShouldTranscribeValidAudio_AndRejectInvalidFile()
    {
        IAiSpeechToTextGenerator generator = Substitute.For<IAiSpeechToTextGenerator>();
        generator.TranscribeAsync(Arg.Any<Stream>(), "speech.webm", "en", Arg.Any<CancellationToken>())
            .Returns("Good morning everyone.");

        var handler = new TranscribeSpeechCommandHandler(generator);

        // 1. Valid mocked IFormFile
        using var validStream = new MemoryStream([0x10, 0x20, 0x30]);
        IFormFile validFormFile = Substitute.For<IFormFile>();
        validFormFile.FileName.Returns("speech.webm");
        validFormFile.ContentType.Returns("audio/webm; codecs=opus");
        validFormFile.Length.Returns(validStream.Length);
        validFormFile.OpenReadStream().Returns(validStream);

        await using (Stream opened = validFormFile.OpenReadStream())
        {
            Result<TranscribedSpeechDto> validResult = await handler.HandleAsync(
                new TranscribeSpeechCommand(opened, validFormFile.FileName, validFormFile.ContentType, validFormFile.Length, "en"),
                CancellationToken.None);

            validResult.IsSuccess.Should().BeTrue();
            validResult.Value.Text.Should().Be("Good morning everyone.");
        }

        // 2. Oversized mocked IFormFile (> 5MB)
        IFormFile oversizedFile = Substitute.For<IFormFile>();
        oversizedFile.FileName.Returns("huge.mp3");
        oversizedFile.ContentType.Returns("audio/mpeg");
        oversizedFile.Length.Returns(TranscribeSpeechCommandHandler.MaxFileSizeBytes + 1);

        using var emptyStream = new MemoryStream();
        Result<TranscribedSpeechDto> sizeResult = await handler.HandleAsync(
            new TranscribeSpeechCommand(emptyStream, oversizedFile.FileName, oversizedFile.ContentType, oversizedFile.Length, "en"),
            CancellationToken.None);

        sizeResult.IsFailure.Should().BeTrue();
        sizeResult.Error.Code.Should().Be("Audio.FileTooLarge");

        // 3. Invalid MIME/extension mocked IFormFile
        IFormFile invalidMimeFile = Substitute.For<IFormFile>();
        invalidMimeFile.FileName.Returns("malware.exe");
        invalidMimeFile.ContentType.Returns("application/octet-stream");
        invalidMimeFile.Length.Returns(64);

        Result<TranscribedSpeechDto> mimeResult = await handler.HandleAsync(
            new TranscribeSpeechCommand(emptyStream, invalidMimeFile.FileName, invalidMimeFile.ContentType, invalidMimeFile.Length, "en"),
            CancellationToken.None);

        mimeResult.IsFailure.Should().BeTrue();
        mimeResult.Error.Code.Should().Be("Audio.UnsupportedFormat");
    }

    [Fact]
    public async Task AudioSttEndpoint_WithValidMultipartAudio_ShouldReturn200WithTranscript()
    {
        const string issuer = "Errify.UnitTests";
        const string audience = "Errify.Clients";
        const string signingKey = "errify-super-secure-unit-test-signing-key-2026";

        IDispatcher mockDispatcher = Substitute.For<IDispatcher>();
        mockDispatcher.SendAsync(Arg.Any<TranscribeSpeechCommand>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(Result.Success(new TranscribedSpeechDto("Hello Errify", "en"))));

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

        using var multipart = new MultipartFormDataContent();
        using var fileContent = new ByteArrayContent([0xFF, 0xFB, 0x90, 0x64]);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
        multipart.Add(fileContent, "file", "sample.mp3");
        multipart.Add(new StringContent("en"), "language");

        HttpResponseMessage response = await client.PostAsync("/api/v1/audio/stt", multipart);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        TranscribedSpeechDto? dto = await response.Content.ReadFromJsonAsync<TranscribedSpeechDto>();
        dto.Should().NotBeNull();
        dto!.Text.Should().Be("Hello Errify");
    }

    [Fact]
    public async Task AudioSttEndpoint_WhenFileTooLargeOrInvalidMimeType_ShouldReturn400ProblemDetails()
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
                builder.ConfigureServices(services =>
                {
                    services.AddScoped<IAiSpeechToTextGenerator, Errify.AIIntegration.Infrastructure.AI.FakeAiSpeechToTextGenerator>();
                    services.AddScoped<IRequestHandler<TranscribeSpeechCommand, Result<TranscribedSpeechDto>>, TranscribeSpeechCommandHandler>();
                });
            });

        using HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateSignedJwt(Guid.NewGuid(), issuer, audience, signingKey));

        // Case A: Invalid MIME type (.txt / text/plain)
        using var invalidMultipart = new MultipartFormDataContent();
        using var txtContent = new ByteArrayContent(Encoding.UTF8.GetBytes("not audio"));
        txtContent.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        invalidMultipart.Add(txtContent, "file", "bad.txt");

        HttpResponseMessage invalidResp = await client.PostAsync("/api/v1/audio/stt", invalidMultipart);
        invalidResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        invalidResp.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        (await invalidResp.Content.ReadAsStringAsync()).Should().Contain("Audio.UnsupportedFormat");

        // Case B: Oversized audio file (> 5 MB)
        byte[] hugePayload = new byte[TranscribeSpeechCommandHandler.MaxFileSizeBytes + 10];
        using var hugeMultipart = new MultipartFormDataContent();
        using var hugeContent = new ByteArrayContent(hugePayload);
        hugeContent.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
        hugeMultipart.Add(hugeContent, "file", "huge.mp3");

        HttpResponseMessage hugeResp = await client.PostAsync("/api/v1/audio/stt", hugeMultipart);
        hugeResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        hugeResp.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        (await hugeResp.Content.ReadAsStringAsync()).Should().Contain("Audio.FileTooLarge");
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

    private sealed class SttStubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, int, HttpResponseMessage> _responder;

        public SttStubHttpMessageHandler(Func<HttpRequestMessage, int, HttpResponseMessage> responder)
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
