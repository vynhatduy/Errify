using System.Text.Json;
using Errify.AdaptiveLearning.Application.Models;
using Errify.AdaptiveLearning.Application.Queries.GetTodayReviewQueue;
using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.ErrorAnalysis.Application.Models;
using Errify.ErrorAnalysis.Application.Queries.GetMyErrorAnalysis;
using Errify.Gamification.Application.Models;
using Errify.Gamification.Application.Queries.GetMyCards;
using Errify.Gamification.Application.Queries.GetMyGamificationProfile;
using Errify.Identity.Application.Queries.GetCurrentAuthUser;
using Errify.Identity.Application.Queries.GetPublicUserIdentity;
using Errify.Identity.Application.Queries.SearchUsersDirectory;
using Errify.Notifications.Application.Models;
using Errify.Notifications.Application.Queries.GetUserNotifications;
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
    public const string UserSearchRateLimitPolicy = "user-search";

    public static RouteGroupBuilder MapUserProfileEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/v1/users")
            .WithTags("Users");

        group.MapGet("/me", GetMeAsync).RequireAuthorization();
        group.MapPatch("/me/settings", UpdateSettingsAsync).RequireAuthorization();
        group.MapPatch("/me/privacy", UpdatePrivacyAsync).RequireAuthorization();
        group.MapGet("/me/export", ExportMyDataAsync).RequireAuthorization();
        group.MapGet("/search", SearchUsersAsync)
            .AllowAnonymous()
            .RequireRateLimiting(UserSearchRateLimitPolicy);
        group.MapGet("/{id:guid}", GetPublicUserProfileAsync)
            .AllowAnonymous()
            .RequireRateLimiting(UserSearchRateLimitPolicy);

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

    private static async Task<IResult> ExportMyDataAsync(
        IDispatcher dispatcher,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        Result<CurrentAuthUserResponse> accountResult = await dispatcher.SendAsync(
            new GetCurrentAuthUserQuery(userId),
            cancellationToken);

        if (accountResult.IsFailure)
        {
            return ProblemResultMapper.ToProblem(
                accountResult.Error,
                StatusCodes.Status404NotFound,
                "User Not Found",
                httpContext);
        }

        Result<UserProfileDto> profileResult = await dispatcher.SendAsync(
            new GetMyProfileQuery(userId),
            cancellationToken);

        Result<GamificationProfileDto> gamificationResult = await dispatcher.SendAsync(
            new GetMyGamificationProfileQuery(userId),
            cancellationToken);

        Result<MyCardsCollectionDto> cardsResult = await dispatcher.SendAsync(
            new GetMyCardsQuery(userId),
            cancellationToken);

        Result<IReadOnlyList<UserErrorSummaryDto>> errorsResult = await dispatcher.SendAsync(
            new GetMyErrorAnalysisQuery(userId),
            cancellationToken);

        Result<DailyReviewQueueDto> reviewResult = await dispatcher.SendAsync(
            new GetTodayReviewQueueQuery(userId),
            cancellationToken);

        Result<IReadOnlyList<NotificationDto>> notificationsResult = await dispatcher.SendAsync(
            new GetUserNotificationsQuery(userId, 100),
            cancellationToken);

        DateTimeOffset exportedAtUtc = timeProvider.GetUtcNow();
        GamificationProfileDto gamification = gamificationResult.IsSuccess
            ? gamificationResult.Value
            : new GamificationProfileDto(userId, 0, 0, 0, null);

        var exportPayload = new
        {
            SchemaVersion = "1.0",
            ExportedAtUtc = exportedAtUtc,
            Account = new
            {
                accountResult.Value.UserId,
                accountResult.Value.Email,
                accountResult.Value.DisplayName,
                accountResult.Value.Bio,
                accountResult.Value.PhoneNumber,
                accountResult.Value.Role,
                accountResult.Value.IsEmailVerified,
                accountResult.Value.CreatedAtUtc
            },
            Profile = profileResult.IsSuccess ? profileResult.Value : null,
            Gamification = new
            {
                gamification.TotalXp,
                Level = (gamification.TotalXp / 100) + 1,
                gamification.CurrentStreak,
                gamification.HighestStreak,
                gamification.LastActiveDateUtc
            },
            Cards = cardsResult.IsSuccess
                ? new
                {
                    cardsResult.Value.OwnedCount,
                    cardsResult.Value.TotalCount,
                    OwnedCards = cardsResult.Value.Cards.Where(static c => c.IsOwned).ToList()
                }
                : null,
            ErrorAnalysis = errorsResult.IsSuccess ? errorsResult.Value : [],
            TodayReviewQueue = reviewResult.IsSuccess ? reviewResult.Value : null,
            Notifications = notificationsResult.IsSuccess ? notificationsResult.Value : []
        };

        string json = JsonSerializer.Serialize(
            exportPayload,
            new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });

        string fileName = $"errify-data-export-{exportedAtUtc:yyyyMMdd-HHmmss}.json";
        httpContext.Response.Headers.ContentDisposition = $"attachment; filename=\"{fileName}\"";
        return Results.Text(json, "application/json; charset=utf-8");
    }

    private static async Task<IResult> SearchUsersAsync(
        string? q,
        int? take,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Guid? viewerUserId = httpContext.User.TryGetUserId(out Guid parsedId) ? parsedId : null;
        bool viewerIsAdmin = httpContext.User.IsInRole("Admin");

        Result<IReadOnlyList<UserDirectoryItemDto>> result = await dispatcher.SendAsync(
            new SearchUsersDirectoryQuery(q ?? string.Empty, take ?? 8, viewerUserId, viewerIsAdmin),
            cancellationToken);

        if (viewerIsAdmin || result.Value.Count == 0)
        {
            return Results.Ok(result.Value);
        }

        List<UserDirectoryItemDto> visible = [];
        foreach (UserDirectoryItemDto item in result.Value)
        {
            if (viewerUserId.HasValue && viewerUserId.Value == item.UserId)
            {
                visible.Add(item);
                continue;
            }

            Result<UserProfileDto> profileResult = await dispatcher.SendAsync(
                new GetMyProfileQuery(item.UserId),
                cancellationToken);
            if (profileResult.IsSuccess && profileResult.Value.PrivacySettings.ProfilePublic)
            {
                visible.Add(item);
            }
        }

        return Results.Ok(visible);
    }

    private static async Task<IResult> GetPublicUserProfileAsync(
        Guid id,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Guid? viewerUserId = httpContext.User.TryGetUserId(out Guid parsedId) ? parsedId : null;
        bool viewerIsAdmin = httpContext.User.IsInRole("Admin");
        bool isOwnProfile = viewerUserId.HasValue && viewerUserId.Value == id;

        Result<PublicUserIdentityDto> identityResult = await dispatcher.SendAsync(
            new GetPublicUserIdentityQuery(id, viewerUserId, viewerIsAdmin),
            cancellationToken);

        if (identityResult.IsFailure)
        {
            return ProblemResultMapper.ToProblem(
                identityResult.Error,
                StatusCodes.Status404NotFound,
                "User Not Found",
                httpContext);
        }

        PublicUserIdentityDto identity = identityResult.Value;

        Result<UserProfileDto> profileResult = await dispatcher.SendAsync(
            new GetMyProfileQuery(id),
            cancellationToken);

        bool profilePublic = profileResult.IsSuccess && profileResult.Value.PrivacySettings.ProfilePublic;
        bool showFavoriteMistakes = profileResult.IsSuccess && profileResult.Value.PrivacySettings.ShowFavoriteMistakes;
        bool showTitles = profileResult.IsSuccess && profileResult.Value.PrivacySettings.ShowTitles;
        bool canViewDetails = isOwnProfile || viewerIsAdmin || profilePublic;

        if (!canViewDetails)
        {
            return Results.Ok(new PublicUserProfileHttpResponse(
                identity.UserId,
                identity.DisplayName,
                EmailPreview: string.Empty,
                Bio: null,
                Role: string.Empty,
                identity.CreatedAtUtc,
                IsOwnProfile: false,
                IsPrivate: true,
                ShowFavoriteMistakes: false,
                ShowTitles: false,
                TotalXp: 0,
                CurrentStreak: 0,
                HighestStreak: 0,
                LastActiveDateUtc: null,
                TopErrors: []));
        }

        Result<GamificationProfileDto> gamificationResult = await dispatcher.SendAsync(
            new GetMyGamificationProfileQuery(id),
            cancellationToken);

        IReadOnlyList<UserErrorSummaryDto> topErrors = [];
        if (isOwnProfile || viewerIsAdmin || showFavoriteMistakes)
        {
            Result<IReadOnlyList<UserErrorSummaryDto>> errorsResult = await dispatcher.SendAsync(
                new GetMyErrorAnalysisQuery(id),
                cancellationToken);
            if (errorsResult.IsSuccess)
            {
                topErrors = errorsResult.Value.Take(5).ToList();
            }
        }

        GamificationProfileDto gamification = gamificationResult.IsSuccess
            ? gamificationResult.Value
            : new GamificationProfileDto(id, 0, 0, 0, null);

        return Results.Ok(new PublicUserProfileHttpResponse(
            identity.UserId,
            identity.DisplayName,
            identity.EmailPreview,
            identity.Bio,
            identity.Role,
            identity.CreatedAtUtc,
            IsOwnProfile: isOwnProfile,
            IsPrivate: false,
            ShowFavoriteMistakes: showFavoriteMistakes,
            ShowTitles: showTitles,
            TotalXp: gamification.TotalXp,
            CurrentStreak: gamification.CurrentStreak,
            HighestStreak: gamification.HighestStreak,
            LastActiveDateUtc: gamification.LastActiveDateUtc,
            TopErrors: topErrors));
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

    private sealed record PublicUserProfileHttpResponse(
        Guid UserId,
        string DisplayName,
        string EmailPreview,
        string? Bio,
        string Role,
        DateTimeOffset JoinedAtUtc,
        bool IsOwnProfile,
        bool IsPrivate,
        bool ShowFavoriteMistakes,
        bool ShowTitles,
        int TotalXp,
        int CurrentStreak,
        int HighestStreak,
        DateTimeOffset? LastActiveDateUtc,
        IReadOnlyList<UserErrorSummaryDto> TopErrors);
}
