using System.IO.Compression;
using System.Net;
using System.Text;
using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Commands.TestAiConnection;
using Errify.AIIntegration.Application.Models;
using Errify.AIIntegration.Infrastructure.Security;
using Errify.Dictation.Application.Services;
using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Commands.ChangeMyPassword;
using Errify.Identity.Application.Commands.ResendEmailOtp;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Results;
using Errify.Web.Services.Markdown;
using FluentAssertions;
using NSubstitute;

namespace Errify.Tests.Unit.Security;

[Trait("Category", "Unit")]
public sealed class SecurityAuditRemediationTests
{
    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("10.0.0.1", true)]
    [InlineData("172.16.0.10", true)]
    [InlineData("192.168.1.50", true)]
    [InlineData("169.254.169.254", true)]
    [InlineData("::1", true)]
    [InlineData("1.1.1.1", false)]
    [InlineData("8.8.8.8", false)]
    public void OutboundUrlGuard_IsDisallowedIpAddress_ShouldBlockPrivateAndMetadataAddresses(
        string ipText,
        bool expectedBlocked)
    {
        IPAddress ip = IPAddress.Parse(ipText);
        OutboundUrlGuard.IsDisallowedIpAddress(ip).Should().Be(expectedBlocked);
    }

    [Fact]
    public async Task TestAiConnection_WhenCustomBaseUrlProvidedWithoutApiKey_ShouldNotExfiltrateStoredKey()
    {
        IAiRuntimeSettingsProvider settingsProvider = Substitute.For<IAiRuntimeSettingsProvider>();
        settingsProvider.GetEffectiveSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(new EffectiveAiSettings(
                UseRealAi: true,
                Provider: "OpenAI",
                BaseUrl: "https://api.openai.com/v1/",
                ApiKey: "sk-stored-secret-key",
                ChatModel: "gpt-4o-mini",
                TtsModel: "tts-1",
                SttModel: "whisper-1",
                DefaultVoice: "alloy",
                Source: "Database",
                UpdatedAtUtc: DateTimeOffset.UtcNow));

        IAiProviderDiagnosticClient diagnosticClient = Substitute.For<IAiProviderDiagnosticClient>();
        var handler = new TestAiConnectionCommandHandler(settingsProvider, diagnosticClient);

        Result<AiConnectionTestResultDto> result = await handler.HandleAsync(
            new TestAiConnectionCommand(
                Provider: "OpenAI",
                BaseUrl: "https://evil.example/v1/",
                ApiKey: null,
                Model: "gpt-4o-mini"));

        result.IsSuccess.Should().BeTrue();
        result.Value.IsSuccess.Should().BeFalse();
        await diagnosticClient.DidNotReceiveWithAnyArgs()
            .TestConnectionAsync(default!, default!, default!, default!, default);
    }

    [Fact]
    public void SafeMarkdownRenderer_ShouldNeutralizeJavascriptAndDataLinks_WhileAllowingHttps()
    {
        string html = SafeMarkdownRenderer.ToHtml(
            "[evil](javascript:alert(1)) [data](data:text/html,hi) [safe](https://errify.vn)");

        html.Should().NotContain("javascript:");
        html.Should().NotContain("data:text/html");
        html.Should().Contain("https://errify.vn");
    }

    [Fact]
    public void ExplanationHighlightRenderer_WhenInputContainsRawPlaceholderControlChars_ShouldNotThrow()
    {
        Action act = () => ExplanationHighlightRenderer.ToHighlightedHtml("Hello \u0001HL99999\u0002 world");
        act.Should().NotThrow();
    }

    [Fact]
    public void ZipDictationPackParser_WhenManifestDuplicatesSameAudioEntry_ShouldRejectAmplification()
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            ZipArchiveEntry audio = archive.CreateEntry("01.mp3");
            using (Stream s = audio.Open())
            {
                s.Write([0xFF, 0xFB, 0x90, 0x00]);
            }

            ZipArchiveEntry manifest = archive.CreateEntry("manifest.json");
            using (var writer = new StreamWriter(manifest.Open(), Encoding.UTF8))
            {
                writer.Write("""
                {
                  "title": "Dup Test",
                  "contentLevel": "B1",
                  "items": [
                    { "audioFile": "01.mp3", "answerText": "First" },
                    { "audioFile": "01.mp3", "answerText": "Second" }
                  ]
                }
                """);
            }
        }

        ms.Position = 0;
        Result<ParsedDictationPack> result = ZipDictationPackParser.Parse(ms);
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Dictation.InvalidZipFormat");
    }

    [Fact]
    public async Task ChangeMyPassword_WhenSuccessful_ShouldRevokeAllRefreshTokens()
    {
        Guid userId = Guid.NewGuid();
        User user = User.Register(userId, "user@errify.vn", "old-hash", DateTimeOffset.UtcNow);

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        repository.FindByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(user);

        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        IPasswordHasher hasher = Substitute.For<IPasswordHasher>();
        hasher.Verify("OldPass123!", "old-hash").Returns(true);
        hasher.Hash("NewPass456!").Returns("new-hash");

        var handler = new ChangeMyPasswordCommandHandler(repository, unitOfWork, hasher);
        Result result = await handler.HandleAsync(new ChangeMyPasswordCommand(userId, "OldPass123!", "NewPass456!"));

        result.IsSuccess.Should().BeTrue();
        await repository.Received(1).RevokeAllUserRefreshTokensAsync(
            userId,
            Arg.Any<DateTimeOffset>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResendEmailOtp_ShouldInvalidatePriorUnusedTokensBeforeIssuingNewOtp()
    {
        Guid userId = Guid.NewGuid();
        User user = User.Register(userId, "otp@errify.vn", "hash", DateTimeOffset.UtcNow);

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        repository.FindByNormalizedEmailAsync("OTP@ERRIFY.VN", Arg.Any<CancellationToken>()).Returns(user);
        repository.GetLatestVerificationTokenCreatedAtAsync(userId, Arg.Any<CancellationToken>())
            .Returns((DateTimeOffset?)null);

        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        ITokenService tokenService = Substitute.For<ITokenService>();
        tokenService.HashToken(Arg.Any<string>()).Returns("otp-hash");
        IEmailVerificationNotifier notifier = Substitute.For<IEmailVerificationNotifier>();

        var handler = new ResendEmailOtpCommandHandler(
            repository,
            unitOfWork,
            tokenService,
            notifier,
            TimeProvider.System);

        Result result = await handler.HandleAsync(new ResendEmailOtpCommand("otp@errify.vn"));

        result.IsSuccess.Should().BeTrue();
        await repository.Received(1).InvalidateUnusedEmailVerificationTokensAsync(
            userId,
            Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>());
    }
}
