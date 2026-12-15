using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Audio;
using Errify.AIIntegration.Application.Models;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.AIIntegration.Application.Queries.SynthesizeSpeech;

public sealed record SynthesizedAudioDto(
    byte[] AudioBytes,
    string ContentType,
    string ETag);

public sealed record SynthesizeSpeechQuery(
    string Text,
    string? VoiceMode = null) : IRequest<Result<SynthesizedAudioDto>>;

public static class AudioErrors
{
    public static readonly Error EmptyText = new(
        "Audio.EmptyText",
        "Văn bản cần chuyển đổi thành giọng nói không được để trống.");

    public static readonly Error TextTooLong = new(
        "Audio.TextTooLong",
        "Văn bản chuyển đổi giọng nói không được vượt quá 1000 ký tự.");

    public static readonly Error NotConfigured = new(
        "Audio.NotConfigured",
        "Chưa cấu hình API Key hoặc nhà cung cấp AI cho chức năng đọc giọng nói (TTS).");

    public static Error ProviderFailed(string detail) => new(
        "Audio.ProviderFailed",
        $"Nhà cung cấp AI không thể tạo âm thanh TTS: {detail}");
}

public sealed class SynthesizeSpeechQueryHandler
    : IRequestHandler<SynthesizeSpeechQuery, Result<SynthesizedAudioDto>>
{
    public const int MaxTextLength = 1000;

    private readonly IAiAudioGenerator _audioGenerator;
    private readonly IAiRuntimeSettingsProvider? _runtimeSettingsProvider;

    public SynthesizeSpeechQueryHandler(
        IAiAudioGenerator audioGenerator,
        IAiRuntimeSettingsProvider? runtimeSettingsProvider = null)
    {
        _audioGenerator = audioGenerator;
        _runtimeSettingsProvider = runtimeSettingsProvider;
    }

    public async Task<Result<SynthesizedAudioDto>> HandleAsync(
        SynthesizeSpeechQuery request,
        CancellationToken cancellationToken = default)
    {
        string trimmedText = TtsTextSanitizer.SanitizeForSpeech(request.Text);
        if (string.IsNullOrWhiteSpace(trimmedText))
        {
            return Result.Failure<SynthesizedAudioDto>(AudioErrors.EmptyText);
        }

        if (trimmedText.Length > MaxTextLength)
        {
            return Result.Failure<SynthesizedAudioDto>(AudioErrors.TextTooLong);
        }

        EffectiveAiSettings? effective = _runtimeSettingsProvider is not null
            ? await _runtimeSettingsProvider.GetEffectiveSettingsAsync(cancellationToken).ConfigureAwait(false)
            : null;

        string voice = string.IsNullOrWhiteSpace(request.VoiceMode) && effective is not null
            ? AudioKeyHasher.NormalizeVoice(effective.DefaultVoice)
            : AudioKeyHasher.NormalizeVoice(request.VoiceMode);

        string cacheKey = effective is not null
            ? AudioKeyHasher.ComputeScopedKey(trimmedText, voice, effective.UseRealAi, effective.Provider, effective.TtsModel)
            : AudioKeyHasher.ComputeKey(trimmedText, voice);

        byte[] bytes;
        try
        {
            bytes = await _audioGenerator
                .GenerateAudioAsync(trimmedText, voice, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (AiAudioSynthesisException)
        {
            return Result.Failure<SynthesizedAudioDto>(
                AudioErrors.ProviderFailed("Không thể tạo âm thanh từ nhà cung cấp TTS lúc này."));
        }
        catch (InvalidOperationException)
        {
            return Result.Failure<SynthesizedAudioDto>(
                new Error(AudioErrors.NotConfigured.Code, "Dịch vụ TTS chưa được cấu hình."));
        }
        catch (HttpRequestException)
        {
            return Result.Failure<SynthesizedAudioDto>(
                AudioErrors.ProviderFailed("Không thể kết nối tới nhà cung cấp TTS."));
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<SynthesizedAudioDto>(
                AudioErrors.ProviderFailed("Quá thời gian chờ phản hồi từ nhà cung cấp TTS."));
        }

        if (bytes.Length == 0)
        {
            return Result.Failure<SynthesizedAudioDto>(
                AudioErrors.ProviderFailed("Nhà cung cấp trả về dữ liệu âm thanh rỗng."));
        }

        string contentType = AudioKeyHasher.DetectAudioContentType(bytes);
        return Result.Success(new SynthesizedAudioDto(bytes, contentType, $"\"{cacheKey}\""));
    }
}
