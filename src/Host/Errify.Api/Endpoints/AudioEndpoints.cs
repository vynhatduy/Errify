using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Audio;
using Errify.AIIntegration.Application.Commands.TranscribeSpeech;
using Errify.AIIntegration.Application.Models;
using Errify.AIIntegration.Application.Queries.SynthesizeSpeech;
using Errify.Api.Infrastructure;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;

namespace Errify.Api.Endpoints;

internal static class AudioEndpoints
{
    private const string CacheControlHeaderValue = "private, max-age=3600, must-revalidate";

    public static RouteGroupBuilder MapAudioEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/v1/audio")
            .WithTags("Audio TTS/STT")
            .RequireAuthorization();

        group.MapGet("/tts", SynthesizeTtsAsync);
        group.MapPost("/stt", TranscribeSttAsync)
            .DisableAntiforgery()
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(6 * 1024 * 1024));

        return group;
    }

    private static async Task<IResult> TranscribeSttAsync(
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.Request.HasFormContentType)
        {
            return ProblemResultMapper.ToProblem(
                SpeechToTextErrors.EmptyAudioFile,
                StatusCodes.Status400BadRequest,
                "Invalid Multipart Audio Request",
                httpContext);
        }

        IFormCollection form = await httpContext.Request.ReadFormAsync(cancellationToken);
        IFormFile? file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
        string? language = form["language"].FirstOrDefault();

        if (file is null || file.Length <= 0)
        {
            return ProblemResultMapper.ToProblem(
                SpeechToTextErrors.EmptyAudioFile,
                StatusCodes.Status400BadRequest,
                "Invalid Audio File",
                httpContext);
        }

        if (file.Length > TranscribeSpeechCommandHandler.MaxFileSizeBytes)
        {
            return ProblemResultMapper.ToProblem(
                SpeechToTextErrors.FileTooLarge,
                StatusCodes.Status400BadRequest,
                "Audio File Too Large",
                httpContext);
        }

        await using Stream stream = file.OpenReadStream();
        Result<TranscribedSpeechDto> result = await dispatcher.SendAsync(
            new TranscribeSpeechCommand(
                stream,
                file.FileName,
                file.ContentType,
                file.Length,
                language),
            cancellationToken);

        if (result.IsFailure)
        {
            return ProblemResultMapper.ToProblem(
                result.Error,
                StatusCodes.Status400BadRequest,
                "Speech-to-Text Validation Failed",
                httpContext);
        }

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> SynthesizeTtsAsync(
        [FromQuery] string? text,
        [FromQuery] string? voice,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        string trimmedText = TtsTextSanitizer.SanitizeForSpeech(text);
        if (string.IsNullOrWhiteSpace(trimmedText))
        {
            return ProblemResultMapper.ToProblem(
                AudioErrors.EmptyText,
                StatusCodes.Status400BadRequest,
                "Invalid Audio Request",
                httpContext);
        }

        if (trimmedText.Length > SynthesizeSpeechQueryHandler.MaxTextLength)
        {
            return ProblemResultMapper.ToProblem(
                AudioErrors.TextTooLong,
                StatusCodes.Status400BadRequest,
                "Invalid Audio Request",
                httpContext);
        }

        IAiRuntimeSettingsProvider? runtimeSettingsProvider =
            httpContext.RequestServices.GetService<IAiRuntimeSettingsProvider>();
        EffectiveAiSettings? effective = runtimeSettingsProvider is not null
            ? await runtimeSettingsProvider.GetEffectiveSettingsAsync(cancellationToken)
            : null;

        string normalizedVoice = string.IsNullOrWhiteSpace(voice) && effective is not null
            ? AudioKeyHasher.NormalizeVoice(effective.DefaultVoice)
            : AudioKeyHasher.NormalizeVoice(voice);

        string etag = effective is not null
            ? $"\"{AudioKeyHasher.ComputeScopedKey(trimmedText, normalizedVoice, effective.UseRealAi, effective.Provider, effective.TtsModel)}\""
            : $"\"{AudioKeyHasher.ComputeKey(trimmedText, normalizedVoice)}\"";

        if (MatchesIfNoneMatch(httpContext.Request.Headers.IfNoneMatch, etag))
        {
            httpContext.Response.Headers.ETag = etag;
            httpContext.Response.Headers.CacheControl = CacheControlHeaderValue;
            return Results.StatusCode(StatusCodes.Status304NotModified);
        }

        Result<SynthesizedAudioDto> result = await dispatcher.SendAsync(
            new SynthesizeSpeechQuery(trimmedText, normalizedVoice),
            cancellationToken);

        if (result.IsFailure)
        {
            int statusCode = result.Error.Code switch
            {
                "Audio.ProviderFailed" => StatusCodes.Status502BadGateway,
                "Audio.NotConfigured" => StatusCodes.Status422UnprocessableEntity,
                _ => StatusCodes.Status400BadRequest
            };

            return ProblemResultMapper.ToProblem(
                result.Error,
                statusCode,
                "Audio Synthesis Failed",
                httpContext);
        }

        httpContext.Response.Headers.ETag = result.Value.ETag;
        httpContext.Response.Headers.CacheControl = CacheControlHeaderValue;

        return Results.File(result.Value.AudioBytes, result.Value.ContentType, enableRangeProcessing: true);
    }

    private static bool MatchesIfNoneMatch(StringValues ifNoneMatchValues, string currentETag)
    {
        foreach (string? rawHeader in ifNoneMatchValues)
        {
            if (string.IsNullOrWhiteSpace(rawHeader))
            {
                continue;
            }

            foreach (string candidate in rawHeader.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                string normalized = candidate.StartsWith("W/", StringComparison.OrdinalIgnoreCase)
                    ? candidate[2..].Trim()
                    : candidate;

                if (string.Equals(normalized, "*", StringComparison.Ordinal) ||
                    string.Equals(normalized, currentETag, StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
