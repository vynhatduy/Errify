using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Audio;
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
}

public sealed class SynthesizeSpeechQueryHandler
    : IRequestHandler<SynthesizeSpeechQuery, Result<SynthesizedAudioDto>>
{
    public const int MaxTextLength = 1000;
    private const string Mp3ContentType = "audio/mpeg";

    private readonly IAiAudioGenerator _audioGenerator;

    public SynthesizeSpeechQueryHandler(IAiAudioGenerator audioGenerator)
    {
        _audioGenerator = audioGenerator;
    }

    public async Task<Result<SynthesizedAudioDto>> HandleAsync(
        SynthesizeSpeechQuery request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Text))
        {
            return Result.Failure<SynthesizedAudioDto>(AudioErrors.EmptyText);
        }

        string trimmedText = request.Text.Trim();
        if (trimmedText.Length > MaxTextLength)
        {
            return Result.Failure<SynthesizedAudioDto>(AudioErrors.TextTooLong);
        }

        string voice = AudioKeyHasher.NormalizeVoice(request.VoiceMode);
        string cacheKey = AudioKeyHasher.ComputeKey(trimmedText, voice);
        byte[] bytes = await _audioGenerator
            .GenerateAudioAsync(trimmedText, voice, cancellationToken)
            .ConfigureAwait(false);

        return Result.Success(new SynthesizedAudioDto(bytes, Mp3ContentType, $"\"{cacheKey}\""));
    }
}
