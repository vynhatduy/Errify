using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.Identity.Application;
using Errify.Identity.Application.Commands.DeleteUser;
using Errify.Identity.Application.Commands.LockUser;
using Errify.Identity.Application.Commands.UnlockUser;
using Errify.Identity.Application.Commands.UpdateAdminUser;
using Errify.Identity.Application.Commands.UpdateUserRole;
using Errify.Identity.Application.Queries.ListAdminUsers;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Api.Endpoints;

internal static class AdminUserEndpoints
{
    public static RouteGroupBuilder MapAdminUserEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/v1/admin/users")
            .WithTags("Admin Users")
            .RequireAuthorization("AdminOnly");

        group.MapGet("/", ListAsync);
        group.MapPut("/{id:guid}", UpdateAsync);
        group.MapPatch("/{id:guid}/role", UpdateRoleAsync);
        group.MapPost("/{id:guid}/lock", LockAsync);
        group.MapPost("/{id:guid}/unlock", UnlockAsync);
        group.MapDelete("/{id:guid}", DeleteAsync);

        return group;
    }

    private static async Task<IResult> ListAsync(
        string? search,
        string? role,
        bool? verified,
        bool? locked,
        string? sortBy,
        string? sortDir,
        int? skip,
        int? take,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        Result<AdminUsersPageDto> result = await dispatcher.SendAsync(
            new ListAdminUsersQuery(
                search,
                skip ?? 0,
                take ?? 50,
                role,
                verified,
                locked,
                sortBy,
                sortDir),
            cancellationToken);

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> UpdateAsync(
        Guid id,
        UpdateAdminUserHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid actorUserId))
        {
            return Results.Unauthorized();
        }

        Result<AdminUserDto> result = await dispatcher.SendAsync(
            new UpdateAdminUserCommand(
                id,
                request.Role,
                request.IsEmailVerified,
                request.LockAction,
                request.LockDurationMinutes,
                actorUserId),
            cancellationToken);

        if (result.IsFailure)
        {
            return MapUserError(result.Error, httpContext, "Invalid User Update");
        }

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> UpdateRoleAsync(
        Guid id,
        UpdateUserRoleHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid actorUserId))
        {
            return Results.Unauthorized();
        }

        Result<AdminUserDto> result = await dispatcher.SendAsync(
            new UpdateUserRoleCommand(id, request.Role, actorUserId),
            cancellationToken);

        if (result.IsFailure)
        {
            return MapUserError(result.Error, httpContext, "Invalid Role Update");
        }

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> LockAsync(
        Guid id,
        LockUserHttpRequest? request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid actorUserId))
        {
            return Results.Unauthorized();
        }

        int durationMinutes = request?.DurationMinutes ?? 1440;
        Result<AdminUserDto> result = await dispatcher.SendAsync(
            new LockUserCommand(id, durationMinutes, actorUserId),
            cancellationToken);

        if (result.IsFailure)
        {
            return MapUserError(result.Error, httpContext, "Invalid Lock Request");
        }

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> UnlockAsync(
        Guid id,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<AdminUserDto> result = await dispatcher.SendAsync(
            new UnlockUserCommand(id),
            cancellationToken);

        if (result.IsFailure)
        {
            return MapUserError(result.Error, httpContext, "Unlock Failed");
        }

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> DeleteAsync(
        Guid id,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid actorUserId))
        {
            return Results.Unauthorized();
        }

        Result result = await dispatcher.SendAsync(
            new DeleteUserCommand(id, actorUserId),
            cancellationToken);

        if (result.IsFailure)
        {
            return MapUserError(result.Error, httpContext, "Invalid Delete Request");
        }

        return Results.NoContent();
    }

    private static IResult MapUserError(Error error, HttpContext httpContext, string defaultTitle)
    {
        int statusCode = error == IdentityErrors.UserNotFound
            ? StatusCodes.Status404NotFound
            : error == IdentityErrors.ConcurrencyConflict
                ? StatusCodes.Status409Conflict
                : StatusCodes.Status422UnprocessableEntity;

        string title = statusCode == StatusCodes.Status404NotFound
            ? "User Not Found"
            : statusCode == StatusCodes.Status409Conflict
                ? "Concurrency Conflict"
                : defaultTitle;

        return ProblemResultMapper.ToProblem(error, statusCode, title, httpContext);
    }

    private sealed record UpdateUserRoleHttpRequest(string Role);

    private sealed record UpdateAdminUserHttpRequest(
        string Role,
        bool IsEmailVerified,
        string? LockAction = "keep",
        int? LockDurationMinutes = null);

    private sealed record LockUserHttpRequest(int DurationMinutes = 1440);
}
