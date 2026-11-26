using Errify.AIIntegration.Application.Abstractions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.AIIntegration.Application.Commands.TranscribeSpeech;

public sealed record TranscribedSpeechDto(
    string Text,
    string Language);

public sealed record TranscribeSpeechCommand(
    Stream AudioStream,
    string FileName,
    string ContentType,
    long FileLength,
    string? Language = "en") : IRequest<Result<TranscribedSpeechDto>>;

public static class SpeechToTextErrors
{
    public static readonly Error EmptyAudioFile = new(
        "Audio.EmptyFile",
        "Vui lòng tải lên tệp ghi âm hợp lệ.");

    public static readonly Error FileTooLarge = new(
        "Audio.FileTooLarge",
        "Tệp âm thanh vượt quá giới hạn tối đa 5 MB.");

    public static readonly Error UnsupportedFormat = new(
        "Audio.UnsupportedFormat",
        "Định dạng âm thanh không được hỗ trợ. Chỉ chấp nhận mp3, wav, webm, m4a hoặc ogg.");
}

public sealed class TranscribeSpeechCommandHandler
    : IRequestHandler<TranscribeSpeechCommand, Result<TranscribedSpeechDto>>
{
    public const long MaxFileSizeBytes = 5L * 1024 * 1024;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".wav", ".webm", ".m4a", ".ogg"
    };

    private static readonly HashSet<string> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "audio/mpeg",
        "audio/mp3",
        "audio/wav",
        "audio/x-wav",
        "audio/wave",
        "audio/webm",
        "audio/mp4",
        "audio/m4a",
        "audio/x-m4a",
        "audio/ogg",
        "application/ogg"
    };

    private readonly IAiSpeechToTextGenerator _sttGenerator;

    public TranscribeSpeechCommandHandler(IAiSpeechToTextGenerator sttGenerator)
    {
        _sttGenerator = sttGenerator;
    }

    public async Task<Result<TranscribedSpeechDto>> HandleAsync(
        TranscribeSpeechCommand request,
        CancellationToken cancellationToken = default)
    {
        if (request.FileLength <= 0 || request.AudioStream is null)
        {
            return Result.Failure<TranscribedSpeechDto>(SpeechToTextErrors.EmptyAudioFile);
        }

        if (request.FileLength > MaxFileSizeBytes)
        {
            return Result.Failure<TranscribedSpeechDto>(SpeechToTextErrors.FileTooLarge);
        }

        if (!IsSupportedAudioFormat(request.FileName, request.ContentType))
        {
            return Result.Failure<TranscribedSpeechDto>(SpeechToTextErrors.UnsupportedFormat);
        }

        string safeFileName = string.IsNullOrWhiteSpace(request.FileName)
            ? "recording.webm"
            : Path.GetFileName(request.FileName.Trim());

        string language = string.IsNullOrWhiteSpace(request.Language)
            ? "en"
            : request.Language.Trim().ToLowerInvariant();

        string transcript = await _sttGenerator
            .TranscribeAsync(request.AudioStream, safeFileName, language, cancellationToken)
            .ConfigureAwait(false);

        return Result.Success(new TranscribedSpeechDto(transcript.Trim(), language));
    }

    public static bool IsSupportedAudioFormat(string? fileName, string? contentType)
    {
        string extension = string.IsNullOrWhiteSpace(fileName)
            ? string.Empty
            : Path.GetExtension(fileName.Trim());

        if (string.IsNullOrEmpty(extension) || !AllowedExtensions.Contains(extension))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(contentType))
        {
            return false;
        }

        int semicolonIndex = contentType.IndexOf(';', StringComparison.Ordinal);
        string baseMimeType = (semicolonIndex >= 0 ? contentType[..semicolonIndex] : contentType).Trim();

        return AllowedMimeTypes.Contains(baseMimeType);
    }
}
