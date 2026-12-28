using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.Learning.Application;
using Errify.Learning.Application.Commands.StartSession;
using Errify.Learning.Application.Commands.SubmitAnswer;
using Errify.Learning.Application.Models;
using Errify.Learning.Application.Queries.GetLearningSession;
using Errify.Learning.Application.Queries.GetTodayPracticeSummary;
using Errify.Learning.Domain.Enums;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Api.Endpoints;

internal static class LearningSessionEndpoints
{
    public static RouteGroupBuilder MapLearningSessionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/v1/learning/sessions")
            .WithTags("Learning Sessions")
            .RequireAuthorization();

        group.MapPost("/", StartSessionAsync);
        group.MapGet("/today-summary", GetTodaySummaryAsync);
        group.MapGet("/{id:guid}", GetSessionAsync);
        group.MapPost("/{id:guid}/questions/{questionId:guid}/submit", SubmitAnswerAsync);

        return group;
    }

    private static async Task<IResult> GetTodaySummaryAsync(
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<TodayPracticeSummaryDto> result = await dispatcher.SendAsync(
            new GetTodayPracticeSummaryQuery(userId),
            cancellationToken);

        return result.IsFailure
            ? MapFailure(result.Error, httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> StartSessionAsync(
        StartSessionHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<LearningSessionDto> result = await dispatcher.SendAsync(
            new StartSessionCommand(
                userId,
                request.QuestionCount,
                request.ContentLevel,
                request.ErrorPatternCode,
                request.Mode,
                request.SourceCardId),
            cancellationToken);

        return result.IsFailure
            ? MapFailure(result.Error, httpContext)
            : Results.Created($"/api/v1/learning/sessions/{result.Value.SessionId}", result.Value);
    }

    private static async Task<IResult> GetSessionAsync(
        Guid id,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<LearningSessionDto> result = await dispatcher.SendAsync(
            new GetLearningSessionQuery(id, userId),
            cancellationToken);

        return result.IsFailure
            ? MapFailure(result.Error, httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> SubmitAnswerAsync(
        Guid id,
        Guid questionId,
        SubmitAnswerHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<SubmitAnswerResultDto> result = await dispatcher.SendAsync(
            new SubmitAnswerCommand(id, userId, questionId, request.AnswerOptionId),
            cancellationToken);

        return result.IsFailure
            ? MapFailure(result.Error, httpContext)
            : Results.Ok(result.Value);
    }

    private static IResult MapFailure(Error error, HttpContext httpContext)
    {
        if (error == LearningErrors.ForbiddenSessionAccess)
        {
            return ProblemResultMapper.ToProblem(error, StatusCodes.Status403Forbidden, "Forbidden", httpContext);
        }

        if (error == LearningErrors.SessionNotFound)
        {
            return ProblemResultMapper.ToProblem(error, StatusCodes.Status404NotFound, "Not Found", httpContext);
        }

        if (error == LearningErrors.ConcurrencyConflict)
        {
            return ProblemResultMapper.ToProblem(error, StatusCodes.Status409Conflict, "Concurrency Conflict", httpContext);
        }

        return ProblemResultMapper.ToProblem(error, StatusCodes.Status400BadRequest, "Learning Request Failed", httpContext);
    }

    private sealed record StartSessionHttpRequest(
        int QuestionCount = 5,
        string? ContentLevel = null,
        string? ErrorPatternCode = null,
        LearningSessionMode Mode = LearningSessionMode.Standard,
        Guid? SourceCardId = null);

    private sealed record SubmitAnswerHttpRequest(Guid AnswerOptionId);
}
