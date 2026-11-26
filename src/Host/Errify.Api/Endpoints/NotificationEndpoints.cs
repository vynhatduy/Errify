using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.Notifications.Application.Commands.MarkNotificationAsRead;
using Errify.Notifications.Application.Errors;
using Errify.Notifications.Application.Models;
using Errify.Notifications.Application.Queries.GetUserNotifications;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using Microsoft.AspNetCore.Mvc;

namespace Errify.Api.Endpoints;

internal static class NotificationEndpoints
{
    public static RouteGroupBuilder MapNotificationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/v1/notifications")
            .WithTags("Notifications")
            .RequireAuthorization();

        group.MapGet("/", GetMyNotificationsAsync);
        group.MapPatch("/{id:guid}/read", MarkAsReadAsync);

        return group;
    }

    private static async Task<IResult> GetMyNotificationsAsync(
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken,
        [FromQuery] int limit = 50)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<IReadOnlyList<NotificationDto>> result = await dispatcher.SendAsync(
            new GetUserNotificationsQuery(userId, limit),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status400BadRequest, "Invalid Request", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> MarkAsReadAsync(
        Guid id,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<NotificationDto> result = await dispatcher.SendAsync(
            new MarkNotificationAsReadCommand(id, userId),
            cancellationToken);

        if (result.IsFailure)
        {
            int statusCode = result.Error == NotificationErrors.NotFound
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;

            return ProblemResultMapper.ToProblem(result.Error, statusCode, "Notification Not Found", httpContext);
        }

        return Results.Ok(result.Value);
    }
}
