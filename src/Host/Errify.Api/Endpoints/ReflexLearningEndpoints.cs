using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.Learning.Application;
using Errify.Learning.Application.Commands.StartReflexSession;
using Errify.Learning.Application.Commands.SubmitReflexAttempt;
using Errify.Learning.Application.Models;
using Errify.Learning.Application.Queries.GetReflexSession;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Api.Endpoints;

internal static class ReflexLearningEndpoints
{
    public static RouteGroupBuilder MapReflexLearningEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/v1/learning/reflex-sessions")
            .WithTags("Reflex Learning")
            .RequireAuthorization();

        group.MapPost("/", StartReflexSessionAsync);
        group.MapGet("/{sessionId:guid}", GetReflexSessionAsync);
        group.MapPost("/{sessionId:guid}/attempt", SubmitReflexAttemptAsync);

        return group;
    }

    private static async Task<IResult> StartReflexSessionAsync(
        StartReflexSessionHttpRequest? request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<ReflexSessionDto> result = await dispatcher.SendAsync(
            new StartReflexSessionCommand(
                userId,
                request?.ClusterCount ?? 3,
                request?.QuestionsPerCluster ?? 3,
                request?.ContentLevel,
                request?.QuestionCount,
                request?.TenseGroup),
            cancellationToken);

        return result.IsFailure
            ? MapFailure(result.Error, httpContext)
            : Results.Created($"/api/v1/learning/reflex-sessions/{result.Value.SessionId}", result.Value);
    }

    private static async Task<IResult> GetReflexSessionAsync(
        Guid sessionId,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<ReflexSessionDto> result = await dispatcher.SendAsync(
            new GetReflexSessionQuery(sessionId, userId),
            cancellationToken);

        return result.IsFailure
            ? MapFailure(result.Error, httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> SubmitReflexAttemptAsync(
        Guid sessionId,
        SubmitReflexAttemptHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<ReflexAttemptResultDto> result = await dispatcher.SendAsync(
            new SubmitReflexAttemptCommand(
                sessionId,
                userId,
                request.QuestionId,
                request.SubmittedText,
                request.SubmittedOptionId,
                request.ResponseTimeMs),
            cancellationToken);

        return result.IsFailure
            ? MapFailure(result.Error, httpContext)
            : Results.Ok(result.Value);
    }

    private static IResult MapFailure(Error error, HttpContext httpContext)
    {
        int statusCode = error == LearningErrors.SessionNotFound
            ? StatusCodes.Status404NotFound
            : error == LearningErrors.ForbiddenSessionAccess
                ? StatusCodes.Status403Forbidden
                : error == LearningErrors.ConcurrencyConflict
                    ? StatusCodes.Status409Conflict
                    : StatusCodes.Status422UnprocessableEntity;

        string title = statusCode switch
        {
            StatusCodes.Status404NotFound => "Not Found",
            StatusCodes.Status403Forbidden => "Forbidden",
            StatusCodes.Status409Conflict => "Concurrency Conflict",
            _ => "Validation Failed"
        };

        return ProblemResultMapper.ToProblem(error, statusCode, title, httpContext);
    }

    private sealed record StartReflexSessionHttpRequest(
        int ClusterCount = 3,
        int QuestionsPerCluster = 3,
        string? ContentLevel = null,
        int? QuestionCount = null,
        string? TenseGroup = null);

    private sealed record SubmitReflexAttemptHttpRequest(
        Guid QuestionId,
        string? SubmittedText = null,
        Guid? SubmittedOptionId = null,
        int? ResponseTimeMs = null);
}
