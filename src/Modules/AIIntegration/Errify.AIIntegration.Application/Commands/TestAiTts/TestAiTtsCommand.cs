using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Audio;
using Errify.AIIntegration.Application.Models;
using Errify.AIIntegration.Application.Queries.SynthesizeSpeech;
using Errify.AIIntegration.Domain.Entities;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.AIIntegration.Application.Commands.TestAiTts;

public sealed record TestAiTtsCommand(
    string Text,
    string? Voice = null,
    bool? UseRealAi = null,
    string? Provider = null,
    string? BaseUrl = null,
    string? ApiKey = null,
    string? TtsModel = null) : IRequest<Result<AiTtsTestResultDto>>;

public sealed class TestAiTtsCommandHandler
    : IRequestHandler<TestAiTtsCommand, Result<AiTtsTestResultDto>>
{
    private readonly IAiRuntimeSettingsProvider _runtimeSettingsProvider;
    private readonly IAiProviderDiagnosticClient _diagnosticClient;

    public TestAiTtsCommandHandler(
        IAiRuntimeSettingsProvider runtimeSettingsProvider,
        IAiProviderDiagnosticClient diagnosticClient)
    {
        _runtimeSettingsProvider = runtimeSettingsProvider;
        _diagnosticClient = diagnosticClient;
    }

    public async Task<Result<AiTtsTestResultDto>> HandleAsync(
        TestAiTtsCommand request,
        CancellationToken cancellationToken = default)
    {
        string trimmedText = TtsTextSanitizer.SanitizeForSpeech(request.Text);
        if (string.IsNullOrWhiteSpace(trimmedText))
        {
            return Result.Failure<AiTtsTestResultDto>(AudioErrors.EmptyText);
        }

        if (trimmedText.Length > SynthesizeSpeechQueryHandler.MaxTextLength)
        {
            return Result.Failure<AiTtsTestResultDto>(AudioErrors.TextTooLong);
        }

        EffectiveAiSettings effective = await _runtimeSettingsProvider
            .GetEffectiveSettingsAsync(cancellationToken)
            .ConfigureAwait(false);

        bool useRealAi = request.UseRealAi ?? effective.UseRealAi;
        string provider = string.IsNullOrWhiteSpace(request.Provider) ? effective.Provider : request.Provider.Trim();
        string rawBaseUrl = string.IsNullOrWhiteSpace(request.BaseUrl) ? effective.BaseUrl : request.BaseUrl.Trim();
        string ttsModel = string.IsNullOrWhiteSpace(request.TtsModel) ? effective.TtsModel : request.TtsModel.Trim();
        string voice = string.IsNullOrWhiteSpace(request.Voice)
            ? AudioKeyHasher.NormalizeVoice(effective.DefaultVoice)
            : AudioKeyHasher.NormalizeVoice(request.Voice);
        string apiKey = string.IsNullOrWhiteSpace(request.ApiKey) ? effective.ApiKey : request.ApiKey.Trim();

        string normalizedBaseUrl = rawBaseUrl;
        if (useRealAi)
        {
            try
            {
                normalizedBaseUrl = AiProviderConfiguration.NormalizeAndValidateBaseUrl(rawBaseUrl);
            }
            catch (DomainException ex)
            {
                return Result.Failure<AiTtsTestResultDto>(ex.Error);
            }

            bool isCustomBaseUrl = !string.IsNullOrWhiteSpace(request.BaseUrl) &&
                !TestAiConnection.TestAiConnectionCommandHandler.IsSameOrigin(normalizedBaseUrl, effective.BaseUrl);
            if (isCustomBaseUrl && string.IsNullOrWhiteSpace(request.ApiKey))
            {
                return Result.Success(new AiTtsTestResultDto(
                    IsSuccess: false,
                    Mode: "AI Thật",
                    Provider: provider,
                    Model: ttsModel,
                    Voice: voice,
                    LatencyMs: 0,
                    ContentType: null,
                    AudioBytesLength: 0,
                    AudioBase64: null,
                    ErrorMessage: "Vui lòng nhập API Key mới khi kiểm thử TTS với BaseUrl khác cấu hình đang lưu."));
            }

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return Result.Success(new AiTtsTestResultDto(
                    IsSuccess: false,
                    Mode: "AI Thật",
                    Provider: provider,
                    Model: ttsModel,
                    Voice: voice,
                    LatencyMs: 0,
                    ContentType: null,
                    AudioBytesLength: 0,
                    AudioBase64: null,
                    ErrorMessage: "Chưa có API Key để kiểm thử phát âm thanh TTS ở chế độ AI Thật."));
            }
        }

        AiTtsTestResultDto result = await _diagnosticClient
            .TestTtsAsync(
                useRealAi,
                provider,
                normalizedBaseUrl,
                apiKey,
                ttsModel,
                voice,
                trimmedText,
                cancellationToken)
            .ConfigureAwait(false);

        return Result.Success(result);
    }
}
