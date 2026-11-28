using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using Errify.UserProfile.Application;
using Errify.UserProfile.Application.Commands.Feedbacks;
using Errify.UserProfile.Application.Models;
using Errify.UserProfile.Domain.Enums;

namespace Errify.Api.Endpoints;

internal static class FeedbackEndpoints
{
    public static void MapFeedbackEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder userGroup = endpoints.MapGroup("/api/v1/feedbacks")
            .WithTags("User Feedbacks")
            .RequireAuthorization();

        userGroup.MapPost("/", SubmitAsync);
        userGroup.MapGet("/mine", ListMineAsync);

        RouteGroupBuilder adminGroup = endpoints.MapGroup("/api/v1/admin/feedbacks")
            .WithTags("Admin Feedbacks")
            .RequireAuthorization("AdminOnly");

        adminGroup.MapGet("/paged", SearchAdminAsync);
        adminGroup.MapPut("/{id:guid}", ResolveAdminAsync);
        adminGroup.MapDelete("/{id:guid}", DeleteAdminAsync);
    }

    private static async Task<IResult> SubmitAsync(
        SubmitFeedbackHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        string displayName = httpContext.User.GetDisplayName();
        string email = httpContext.User.GetEmail();

        Result<UserFeedbackDto> result = await dispatcher.SendAsync(
            new SubmitUserFeedbackCommand(
                userId,
                displayName,
                email,
                request.Category,
                request.Title,
                request.Content),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status422UnprocessableEntity, "Invalid Feedback", httpContext)
            : Results.Created($"/api/v1/feedbacks/{result.Value.Id}", result.Value);
    }

    private static async Task<IResult> ListMineAsync(
        int? skip,
        int? take,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<IReadOnlyList<UserFeedbackDto>> result = await dispatcher.SendAsync(
            new ListMyFeedbacksQuery(userId, skip ?? 0, take ?? 50),
            cancellationToken);

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> SearchAdminAsync(
        string? search,
        FeedbackCategory? category,
        FeedbackStatus? status,
        string? sortBy,
        string? sortDir,
        int? skip,
        int? take,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        Result<AdminFeedbacksPageDto> result = await dispatcher.SendAsync(
            new SearchAdminFeedbacksQuery(
                search,
                category,
                status,
                sortBy,
                sortDir,
                skip ?? 0,
                take ?? 20),
            cancellationToken);

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> ResolveAdminAsync(
        Guid id,
        ResolveFeedbackHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid adminUserId))
        {
            return Results.Unauthorized();
        }

        Result<UserFeedbackDto> result = await dispatcher.SendAsync(
            new ResolveUserFeedbackCommand(id, request.Status, request.AdminReply, adminUserId),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(
                result.Error,
                result.Error == UserProfileErrors.FeedbackNotFound ? StatusCodes.Status404NotFound : StatusCodes.Status422UnprocessableEntity,
                "Feedback Resolution Failed",
                httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> DeleteAdminAsync(
        Guid id,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await dispatcher.SendAsync(new DeleteUserFeedbackCommand(id), cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status404NotFound, "Not Found", httpContext)
            : Results.NoContent();
    }

    private sealed record SubmitFeedbackHttpRequest(
        FeedbackCategory Category,
        string Title,
        string Content);

    private sealed record ResolveFeedbackHttpRequest(
        FeedbackStatus Status,
        string? AdminReply = null);
}
