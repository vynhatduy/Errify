using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.Identity.Application;
using Errify.Identity.Application.Commands.UnlockUser;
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
        group.MapPatch("/{id:guid}/role", UpdateRoleAsync);
        group.MapPost("/{id:guid}/unlock", UnlockAsync);

        return group;
    }

    private static async Task<IResult> ListAsync(
        string? search,
        int? skip,
        int? take,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        Result<AdminUsersPageDto> result = await dispatcher.SendAsync(
            new ListAdminUsersQuery(search, skip ?? 0, take ?? 50),
            cancellationToken);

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
            int statusCode = result.Error == IdentityErrors.UserNotFound
                ? StatusCodes.Status404NotFound
                : result.Error == IdentityErrors.ConcurrencyConflict
                    ? StatusCodes.Status409Conflict
                    : StatusCodes.Status422UnprocessableEntity;

            string title = statusCode == StatusCodes.Status404NotFound
                ? "User Not Found"
                : statusCode == StatusCodes.Status409Conflict
                    ? "Concurrency Conflict"
                    : "Invalid Role Update";

            return ProblemResultMapper.ToProblem(result.Error, statusCode, title, httpContext);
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
            int statusCode = result.Error == IdentityErrors.UserNotFound
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status409Conflict;

            return ProblemResultMapper.ToProblem(
                result.Error,
                statusCode,
                statusCode == StatusCodes.Status404NotFound ? "User Not Found" : "Concurrency Conflict",
                httpContext);
        }

        return Results.Ok(result.Value);
    }

    private sealed record UpdateUserRoleHttpRequest(string Role);
}
