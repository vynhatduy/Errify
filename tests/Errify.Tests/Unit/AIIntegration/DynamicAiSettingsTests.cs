using System.Net;
using System.Text;
using System.Text.Json;
using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Commands.UpdateAdminAiSettings;
using Errify.AIIntegration.Application.Models;
using Errify.AIIntegration.Domain.Entities;
using Errify.AIIntegration.Infrastructure.AI;
using Errify.AIIntegration.Infrastructure.Security;
using Errify.QuestionBank.Contracts;
using Errify.SharedKernel.Results;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Errify.Tests.Unit.AIIntegration;

[Trait("Category", "Unit")]
public sealed class DynamicAiSettingsTests
{
    [Fact]
    public void AesGcmAiSecretProtector_ShouldEncryptDecryptSafely_AndMaskWithoutLeakingSecret()
    {
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AiOptions:EncryptionKey"] = "errify-unit-test-encryption-secret-material"
            })
            .Build();

        var protector = new AesGcmAiSecretProtector(
            Options.Create(new AiIntegrationOptions { EncryptionKey = "errify-unit-test-encryption-secret-material" }),
            config);

        const string rawKey = "sk-live-secret-9876543210abcd";
        string cipher1 = protector.Encrypt(rawKey);
        string cipher2 = protector.Encrypt(rawKey);

        cipher1.Should().StartWith("v1:");
        cipher1.Should().NotBe(cipher2);
        cipher1.Should().NotContain(rawKey);

        protector.Decrypt(cipher1).Should().Be(rawKey);
        protector.Decrypt(cipher2).Should().Be(rawKey);
        protector.Decrypt("corrupted-ciphertext").Should().BeNull();

        string hint = protector.CreateHint(rawKey);
        hint.Should().Be("abcd");
        protector.Mask(hint).Should().Be("••••••••abcd");
    }

    [Fact]
    public async Task UpdateAdminAiSettingsCommandHandler_ShouldPreserveOrClearKey_AndRefreshRuntimeCache()
    {
        var now = new DateTimeOffset(2026, 11, 27, 10, 0, 0, TimeSpan.Zero);
        var timeProvider = new FixedTimeProvider(now);

        IConfiguration config = new ConfigurationBuilder().Build();
        var protector = new AesGcmAiSecretProtector(
            Options.Create(new AiIntegrationOptions { EncryptionKey = "unit-test-key" }),
            config);

        AiProviderConfiguration? stored = null;
        IAiSettingsRepository repository = Substitute.For<IAiSettingsRepository>();
        repository.GetDefaultAsync(Arg.Any<CancellationToken>()).Returns(_ => stored);
        repository.UpsertAsync(Arg.Do<AiProviderConfiguration>(c => stored = c), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        IAiRuntimeSettingsProvider runtimeProvider = Substitute.For<IAiRuntimeSettingsProvider>();
        runtimeProvider.GetEnvironmentFallbackSettings().Returns(new EffectiveAiSettings(
            false,
            "OpenAI",
            "https://api.openai.com/v1/",
            string.Empty,
            "gpt-4o-mini",
            "tts-1",
            "whisper-1",
            "alloy",
            "Environment",
            null));

        var handler = new UpdateAdminAiSettingsCommandHandler(runtimeProvider, protector, timeProvider, repository);

        // 1. Fail when UseRealAi=true without any API key
        Result<AdminAiSettingsDto> missingKeyResult = await handler.HandleAsync(
            new UpdateAdminAiSettingsCommand(true, "OpenAI", "https://api.openai.com/v1/", null, false, "gpt-4o-mini", "tts-1", "whisper-1", "alloy", Guid.NewGuid()),
            CancellationToken.None);

        missingKeyResult.IsFailure.Should().BeTrue();
        missingKeyResult.Error.Code.Should().Be("AiIntegration.ApiKeyRequired");

        // 2. Save new key with Gemini preset -> stored encrypted & masked
        Result<AdminAiSettingsDto> savedResult = await handler.HandleAsync(
            new UpdateAdminAiSettingsCommand(true, "Gemini", "https://generativelanguage.googleapis.com/v1beta/openai", "AIzaTestKey5678", false, "gemini-2.5-flash", "tts-1", "whisper-1", "nova", Guid.NewGuid()),
            CancellationToken.None);

        savedResult.IsSuccess.Should().BeTrue();
        savedResult.Value.HasApiKey.Should().BeTrue();
        savedResult.Value.MaskedApiKey.Should().Be("••••••••5678");
        savedResult.Value.BaseUrl.Should().Be("https://generativelanguage.googleapis.com/v1beta/openai/");
        stored.Should().NotBeNull();
        stored!.EncryptedApiKey.Should().NotContain("AIzaTestKey5678");
        protector.Decrypt(stored.EncryptedApiKey).Should().Be("AIzaTestKey5678");

        // 3. Update model without typing NewApiKey -> preserves existing encrypted key
        Result<AdminAiSettingsDto> modelOnlyUpdate = await handler.HandleAsync(
            new UpdateAdminAiSettingsCommand(true, "Gemini", "https://generativelanguage.googleapis.com/v1beta/openai/", null, false, "gemini-2.5-pro", "tts-1", "whisper-1", "nova", Guid.NewGuid()),
            CancellationToken.None);

        modelOnlyUpdate.IsSuccess.Should().BeTrue();
        modelOnlyUpdate.Value.HasApiKey.Should().BeTrue();
        protector.Decrypt(stored.EncryptedApiKey).Should().Be("AIzaTestKey5678");

        // 4. Clear API key while disabling Real AI
        Result<AdminAiSettingsDto> clearedUpdate = await handler.HandleAsync(
            new UpdateAdminAiSettingsCommand(false, "OpenAI", "https://api.openai.com/v1/", null, true, "gpt-4o-mini", "tts-1", "whisper-1", "alloy", Guid.NewGuid()),
            CancellationToken.None);

        clearedUpdate.IsSuccess.Should().BeTrue();
        clearedUpdate.Value.HasApiKey.Should().BeFalse();
        clearedUpdate.Value.MaskedApiKey.Should().BeNull();
        stored.EncryptedApiKey.Should().BeNull();

        runtimeProvider.Received(3).Invalidate();
        await runtimeProvider.Received(3).GetEffectiveSettingsAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DynamicAiQuestionGenerator_ShouldHotSwitchBetweenFakeAndOpenAiAtRuntime()
    {
        var current = new EffectiveAiSettings(
            false,
            "OpenAI",
            "https://api.openai.com/v1/",
            string.Empty,
            "gpt-4o-mini",
            "tts-1",
            "whisper-1",
            "alloy",
            "Environment",
            null);

        IAiRuntimeSettingsProvider runtimeProvider = Substitute.For<IAiRuntimeSettingsProvider>();
        runtimeProvider.GetCurrentSnapshot().Returns(_ => current);
        runtimeProvider.GetEffectiveSettingsAsync(Arg.Any<CancellationToken>()).Returns(_ => current);

        string openAiJson = JsonSerializer.Serialize(new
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
                                    content = "Hot-reloaded real AI question: She ___ every morning.",
                                    level = "A1",
                                    explanationVi = "Giải thích từ Real AI sau khi hot-reload.",
                                    options = new[]
                                    {
                                        new { text = "runs", isCorrect = true },
                                        new { text = "run", isCorrect = false },
                                        new { text = "running", isCorrect = false }
                                    }
                                }
                            }
                        })
                    }
                }
            }
        });

        using var handler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(openAiJson, Encoding.UTF8, "application/json")
        });
        using var httpClient = new HttpClient(handler);

        var openAiGenerator = new OpenAiQuestionGenerator(
            httpClient,
            Options.Create(new AiIntegrationOptions()),
            NullLogger<OpenAiQuestionGenerator>.Instance,
            runtimeProvider);

        var dynamicGenerator = new DynamicAiQuestionGenerator(runtimeProvider, openAiGenerator);
        var request = new AiQuestionGenerationContractRequest("THIRD_PERSON_S_MISSING", "A1", 1);

        // Mode 1: Fake AI (no HTTP call)
        dynamicGenerator.ProviderName.Should().Be("FakeAiProvider");
        IReadOnlyList<AiGeneratedQuestionContract> fakeResult = await dynamicGenerator.GenerateAsync(request, CancellationToken.None);
        fakeResult.Should().ContainSingle();
        handler.CallCount.Should().Be(0);

        // Hot-switch to Real AI with Gemini settings
        current = new EffectiveAiSettings(
            true,
            "Gemini",
            "https://generativelanguage.googleapis.com/v1beta/openai/",
            "AIzaRuntimeSecret999",
            "gemini-2.5-flash",
            "tts-1",
            "whisper-1",
            "alloy",
            "Database",
            DateTimeOffset.Parse("2026-11-27T10:05:00Z"));

        dynamicGenerator.ProviderName.Should().Be("Gemini");
        IReadOnlyList<AiGeneratedQuestionContract> realResult = await dynamicGenerator.GenerateAsync(request, CancellationToken.None);
        realResult.Should().ContainSingle(q => q.Content.Contains("Hot-reloaded real AI question"));
        handler.CallCount.Should().Be(1);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(responder(request));
        }
    }
}
