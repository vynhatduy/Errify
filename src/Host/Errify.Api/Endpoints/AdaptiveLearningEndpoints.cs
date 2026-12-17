using Errify.AdaptiveLearning.Application;
using Errify.AdaptiveLearning.Application.Commands.GenerateDailyReview;
using Errify.AdaptiveLearning.Application.Commands.SubmitDailyReviewAnswer;
using Errify.AdaptiveLearning.Application.Models;
using Errify.AdaptiveLearning.Application.Queries.GetTodayReviewQueue;
using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Api.Endpoints;

internal static class AdaptiveLearningEndpoints
{
    public static RouteGroupBuilder MapAdaptiveLearningEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/v1/adaptive-learning/daily-reviews")
            .WithTags("Adaptive Learning")
            .RequireAuthorization();

        group.MapPost("/generate", GenerateAsync);
        group.MapGet("/today", GetTodayAsync);
        group.MapPost("/{queueId:guid}/items/{itemId:guid}/submit", SubmitAnswerAsync);

        return group;
    }

    private static async Task<IResult> GenerateAsync(
        GenerateDailyReviewHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<DailyReviewQueueDto> result = await dispatcher.SendAsync(
            new GenerateDailyReviewCommand(
                userId,
                request.TargetQuestionCount,
                request.ContentLevel,
                request.ForceRegenerate),
            cancellationToken);

        if (result.IsFailure)
        {
            int statusCode = result.Error == AdaptiveLearningErrors.NoUserErrorsRecorded
                || result.Error == AdaptiveLearningErrors.NoQuestionsAvailable
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;

            return ProblemResultMapper.ToProblem(
                result.Error,
                statusCode,
                "Daily Review Generation Failed",
                httpContext);
        }

        return Results.Created("/api/v1/adaptive-learning/daily-reviews/today", result.Value);
    }

    private static async Task<IResult> GetTodayAsync(
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<DailyReviewQueueDto> result = await dispatcher.SendAsync(
            new GetTodayReviewQueueQuery(userId),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status404NotFound, "Not Found", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> SubmitAnswerAsync(
        Guid queueId,
        Guid itemId,
        SubmitDailyReviewAnswerHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<SubmitDailyReviewAnswerResultDto> result = await dispatcher.SendAsync(
            new SubmitDailyReviewAnswerCommand(userId, queueId, itemId, request.SubmittedOptionId),
            cancellationToken);

        if (result.IsFailure)
        {
            int statusCode = result.Error == AdaptiveLearningErrors.QueueNotFoundForToday
                || result.Error == AdaptiveLearningErrors.ReviewItemNotFound
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;

            return ProblemResultMapper.ToProblem(
                result.Error,
                statusCode,
                "Daily Review Submit Failed",
                httpContext);
        }

        return Results.Ok(result.Value);
    }

    private sealed record GenerateDailyReviewHttpRequest(
        int TargetQuestionCount = 12,
        string? ContentLevel = null,
        bool ForceRegenerate = false);

    private sealed record SubmitDailyReviewAnswerHttpRequest(Guid SubmittedOptionId);
}
