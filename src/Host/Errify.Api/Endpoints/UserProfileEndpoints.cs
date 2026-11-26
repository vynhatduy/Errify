using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using Errify.UserProfile.Application.Commands.UpdateMyPrivacy;
using Errify.UserProfile.Application.Commands.UpdateMySettings;
using Errify.UserProfile.Application.Models;
using Errify.UserProfile.Application.Queries.GetMyProfile;
using Errify.UserProfile.Domain.Enums;

namespace Errify.Api.Endpoints;

internal static class UserProfileEndpoints
{
    public static RouteGroupBuilder MapUserProfileEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/v1/users")
            .WithTags("Users")
            .RequireAuthorization();

        group.MapGet("/me", GetMeAsync);
        group.MapPatch("/me/settings", UpdateSettingsAsync);
        group.MapPatch("/me/privacy", UpdatePrivacyAsync);

        return group;
    }

    private static async Task<IResult> GetMeAsync(
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<UserProfileDto> result = await dispatcher
            .SendAsync(new GetMyProfileQuery(userId), cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status404NotFound, "Not Found", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> UpdateSettingsAsync(
        UpdateSettingsHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<UserProfileDto> result = await dispatcher.SendAsync(
            new UpdateMySettingsCommand(
                userId,
                request.UiLanguage,
                request.ExplanationLanguage,
                request.ToneMode,
                request.DifficultyPreset,
                request.TimeZone),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status404NotFound, "Not Found", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> UpdatePrivacyAsync(
        UpdatePrivacyHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<UserProfileDto> result = await dispatcher.SendAsync(
            new UpdateMyPrivacyCommand(
                userId,
                request.ProfilePublic,
                request.ShowFavoriteMistakes,
                request.ShowTitles,
                request.LeaderboardOptIn),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status404NotFound, "Not Found", httpContext)
            : Results.Ok(result.Value);
    }

    private sealed record UpdateSettingsHttpRequest(
        string UiLanguage,
        string ExplanationLanguage,
        ToneMode ToneMode,
        DifficultyPreset DifficultyPreset,
        string TimeZone);

    private sealed record UpdatePrivacyHttpRequest(
        bool ProfilePublic,
        bool ShowFavoriteMistakes,
        bool ShowTitles,
        bool LeaderboardOptIn);
}
