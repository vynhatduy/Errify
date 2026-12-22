using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.Dictation.Application;
using Errify.Dictation.Application.Commands.DeleteDictationPack;
using Errify.Dictation.Application.Commands.ImportDictationZip;
using Errify.Dictation.Application.Commands.SubmitDictationAttempt;
using Errify.Dictation.Application.Commands.ToggleDictationPackVisibility;
using Errify.Dictation.Application.Models;
using Errify.Dictation.Application.Queries.GetDictationAudio;
using Errify.Dictation.Application.Queries.GetDictationPackDetail;
using Errify.Dictation.Application.Queries.ListDictationPacks;
using Errify.Dictation.Application.Services;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using Microsoft.AspNetCore.Mvc;

namespace Errify.Api.Endpoints;

internal static class DictationEndpoints
{
    private const long MaxMultipartRequestBytes = ZipDictationPackParser.MaxZipSizeBytes + 2 * 1024 * 1024;

    public static IEndpointRouteBuilder MapDictationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        MapAdminEndpoints(endpoints);
        MapLearnerEndpoints(endpoints);
        return endpoints;
    }

    private static void MapAdminEndpoints(IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder admin = endpoints.MapGroup("/api/v1/admin/dictation")
            .WithTags("Admin Dictation")
            .RequireAuthorization("AdminOnly");

        admin.MapGet("/packs", ListAdminPacksAsync);
        admin.MapGet("/sample-zip", DownloadSampleZip);
        admin.MapPost("/import-zip", ImportZipAsync)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxMultipartRequestBytes));
        admin.MapPatch("/packs/{id:guid}/visibility", ToggleVisibilityAsync);
        admin.MapDelete("/packs/{id:guid}", DeletePackAsync);
    }

    private static void MapLearnerEndpoints(IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/v1/dictation")
            .WithTags("Dictation")
            .RequireAuthorization();

        group.MapGet("/packs", ListPublishedPacksAsync);
        group.MapGet("/packs/{id:guid}", GetPackDetailAsync);
        group.MapGet("/items/{itemId:guid}/audio", StreamAudioAsync);
        group.MapPost("/items/{itemId:guid}/submit", SubmitAttemptAsync);
    }

    private static async Task<IResult> ListAdminPacksAsync(
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<DictationPackListItemDto>> result = await dispatcher.SendAsync(
            new ListDictationPacksQuery(IncludeUnpublished: true),
            cancellationToken);

        return Results.Ok(result.Value);
    }

    private static IResult DownloadSampleZip()
    {
        byte[] bytes = ZipDictationPackParser.BuildSampleZipBytes();
        return Results.File(bytes, "application/zip", "errify-dictation-sample.zip");
    }

    private static async Task<IResult> ImportZipAsync(
        HttpContext httpContext,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid adminUserId))
        {
            return Results.Unauthorized();
        }

        if (!httpContext.Request.HasFormContentType)
        {
            return ProblemResultMapper.ToProblem(
                DictationErrors.EmptyZipFile,
                StatusCodes.Status400BadRequest,
                "Invalid Multipart Request",
                httpContext);
        }

        IFormCollection form = await httpContext.Request.ReadFormAsync(cancellationToken);
        IFormFile? file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();

        if (file is null || file.Length <= 0)
        {
            return ProblemResultMapper.ToProblem(
                DictationErrors.EmptyZipFile,
                StatusCodes.Status400BadRequest,
                "Invalid ZIP File",
                httpContext);
        }

        if (file.Length > ZipDictationPackParser.MaxZipSizeBytes)
        {
            return ProblemResultMapper.ToProblem(
                DictationErrors.ZipTooLarge,
                StatusCodes.Status400BadRequest,
                "ZIP File Too Large",
                httpContext);
        }

        string? title = form["title"].FirstOrDefault();
        string? description = form["description"].FirstOrDefault();
        string? contentLevel = form["contentLevel"].FirstOrDefault();
        bool isPublished = !bool.TryParse(form["isPublished"].FirstOrDefault(), out bool parsedPublished) || parsedPublished;

        await using Stream stream = file.OpenReadStream();
        Result<ImportDictationZipResultDto> result = await dispatcher.SendAsync(
            new ImportDictationZipCommand(
                stream,
                title,
                description,
                contentLevel,
                adminUserId,
                isPublished),
            cancellationToken);

        if (result.IsFailure)
        {
            return ProblemResultMapper.ToProblem(
                result.Error,
                StatusCodes.Status400BadRequest,
                "Dictation ZIP Import Failed",
                httpContext);
        }

        return Results.Created($"/api/v1/dictation/packs/{result.Value.PackId}", result.Value);
    }

    private static async Task<IResult> ToggleVisibilityAsync(
        Guid id,
        ToggleVisibilityHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await dispatcher.SendAsync(
            new ToggleDictationPackVisibilityCommand(id, request.IsPublished),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status404NotFound, "Dictation Pack Not Found", httpContext)
            : Results.NoContent();
    }

    private static async Task<IResult> DeletePackAsync(
        Guid id,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await dispatcher.SendAsync(
            new DeleteDictationPackCommand(id),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status404NotFound, "Dictation Pack Not Found", httpContext)
            : Results.NoContent();
    }

    private static async Task<IResult> ListPublishedPacksAsync(
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<DictationPackListItemDto>> result = await dispatcher.SendAsync(
            new ListDictationPacksQuery(IncludeUnpublished: false),
            cancellationToken);

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> GetPackDetailAsync(
        Guid id,
        HttpContext httpContext,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        Guid? userId = httpContext.User.TryGetUserId(out Guid parsedUserId) ? parsedUserId : null;
        bool isAdmin = httpContext.User.IsInRole("Admin");

        Result<DictationPackDetailDto> result = await dispatcher.SendAsync(
            new GetDictationPackDetailQuery(id, userId, AllowUnpublished: isAdmin),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status404NotFound, "Dictation Pack Not Found", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> StreamAudioAsync(
        Guid itemId,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        bool isAdmin = httpContext.User.IsInRole("Admin");
        Result<DictationAudioFileDto> result = await dispatcher.SendAsync(
            new GetDictationAudioQuery(itemId, AllowUnpublished: isAdmin),
            cancellationToken);

        if (result.IsFailure)
        {
            return ProblemResultMapper.ToProblem(
                result.Error,
                StatusCodes.Status404NotFound,
                "Dictation Audio Not Found",
                httpContext);
        }

        return Results.File(
            result.Value.Content,
            result.Value.ContentType,
            enableRangeProcessing: true);
    }

    private static async Task<IResult> SubmitAttemptAsync(
        Guid itemId,
        SubmitDictationHttpRequest request,
        HttpContext httpContext,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        bool isAdmin = httpContext.User.IsInRole("Admin");
        Result<DictationEvaluationResultDto> result = await dispatcher.SendAsync(
            new SubmitDictationAttemptCommand(userId, itemId, request.SubmittedText ?? string.Empty, AllowUnpublished: isAdmin),
            cancellationToken);

        if (result.IsFailure)
        {
            int statusCode = string.Equals(result.Error.Code, DictationErrors.ItemNotFound.Code, StringComparison.Ordinal)
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;

            return ProblemResultMapper.ToProblem(
                result.Error,
                statusCode,
                "Dictation Submission Failed",
                httpContext);
        }

        if (result.Value.EarnedXp > 0)
        {
            Errify.Gamification.Contracts.IGamificationXpGateway? xpGateway =
                httpContext.RequestServices.GetService<Errify.Gamification.Contracts.IGamificationXpGateway>();
            if (xpGateway is not null)
            {
                await xpGateway.AwardXpAndTouchStreakAsync(userId, result.Value.EarnedXp, cancellationToken);
            }
        }

        return Results.Ok(result.Value);
    }

    private sealed record ToggleVisibilityHttpRequest(bool IsPublished);

    private sealed record SubmitDictationHttpRequest(string? SubmittedText);
}
