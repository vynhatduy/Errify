using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using Errify.UserProfile.Application;
using Errify.UserProfile.Application.Commands.DonationRecords;
using Errify.UserProfile.Application.Commands.UpdateDonationSettings;
using Errify.UserProfile.Application.Models;
using Errify.UserProfile.Application.Queries.GetDonationSettings;

namespace Errify.Api.Endpoints;

internal static class DonationEndpoints
{
    public static void MapDonationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/donation-settings", GetPublicAsync)
            .WithTags("Donation")
            .AllowAnonymous();

        endpoints.MapGet("/api/v1/donation-leaderboard", GetPublicLeaderboardAsync)
            .WithTags("Donation")
            .AllowAnonymous();

        RouteGroupBuilder adminSettingsGroup = endpoints.MapGroup("/api/v1/admin/donation-settings")
            .WithTags("Admin Donation Settings")
            .RequireAuthorization("AdminOnly");

        adminSettingsGroup.MapGet("/", GetAdminAsync);
        adminSettingsGroup.MapPut("/", UpdateAdminAsync);

        RouteGroupBuilder adminRecordsGroup = endpoints.MapGroup("/api/v1/admin/donations/records")
            .WithTags("Admin Donation Records")
            .RequireAuthorization("AdminOnly");

        adminRecordsGroup.MapGet("/", SearchRecordsAsync);
        adminRecordsGroup.MapPost("/", RecordDonationAsync);
        adminRecordsGroup.MapPut("/{id:guid}", UpdateRecordAsync);
        adminRecordsGroup.MapDelete("/{id:guid}", DeleteRecordAsync);
    }

    private static async Task<IResult> GetPublicAsync(
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<DonationSettingsDto> result = await dispatcher
            .SendAsync(new GetDonationSettingsQuery(), cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status400BadRequest, "Donation Settings Error", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> GetPublicLeaderboardAsync(
        int? top,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        Result<DonationLeaderboardDto> result = await dispatcher
            .SendAsync(new GetDonationLeaderboardQuery(top ?? 50), cancellationToken);

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> GetAdminAsync(
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<DonationSettingsDto> result = await dispatcher
            .SendAsync(new GetDonationSettingsQuery(), cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status400BadRequest, "Donation Settings Error", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> UpdateAdminAsync(
        UpdateDonationSettingsHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Guid? userId = httpContext.User.TryGetUserId(out Guid parsedUserId) ? parsedUserId : null;

        Result<DonationSettingsDto> result = await dispatcher.SendAsync(
            new UpdateDonationSettingsCommand(
                request.IsEnabled,
                request.BankName,
                request.AccountNumber,
                request.AccountHolder,
                request.QrImageUrl,
                request.Message,
                userId),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status422UnprocessableEntity, "Invalid Donation Settings", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> SearchRecordsAsync(
        string? search,
        string? sortBy,
        string? sortDir,
        int? skip,
        int? take,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        Result<AdminDonationRecordsPageDto> result = await dispatcher.SendAsync(
            new SearchAdminDonationRecordsQuery(search, sortBy, sortDir, skip ?? 0, take ?? 20),
            cancellationToken);

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> RecordDonationAsync(
        RecordDonationHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid adminUserId))
        {
            return Results.Unauthorized();
        }

        Result<RecordDonationResultDto> result = await dispatcher.SendAsync(
            new RecordDonationCommand(request.DonorName, request.AmountVnd, request.Note, adminUserId),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status422UnprocessableEntity, "Invalid Donation Record", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> UpdateRecordAsync(
        Guid id,
        UpdateDonationRecordHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid adminUserId))
        {
            return Results.Unauthorized();
        }

        Result<DonationRecordDto> result = await dispatcher.SendAsync(
            new UpdateDonationRecordCommand(
                id,
                request.DonorName,
                request.TotalAmountVnd,
                request.DonationCount,
                request.LastNote,
                adminUserId),
            cancellationToken);

        if (result.IsFailure)
        {
            int statusCode = result.Error == UserProfileErrors.DonationRecordNotFound
                ? StatusCodes.Status404NotFound
                : result.Error == UserProfileErrors.DuplicateDonorName
                    ? StatusCodes.Status409Conflict
                    : StatusCodes.Status422UnprocessableEntity;

            return ProblemResultMapper.ToProblem(result.Error, statusCode, "Donation Record Update Failed", httpContext);
        }

        return Results.Ok(result.Value);
    }

    private static async Task<IResult> DeleteRecordAsync(
        Guid id,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await dispatcher.SendAsync(new DeleteDonationRecordCommand(id), cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status404NotFound, "Not Found", httpContext)
            : Results.NoContent();
    }

    private sealed record UpdateDonationSettingsHttpRequest(
        bool IsEnabled,
        string BankName,
        string AccountNumber,
        string? AccountHolder = null,
        string? QrImageUrl = null,
        string? Message = null);

    private sealed record RecordDonationHttpRequest(
        string DonorName,
        long AmountVnd,
        string? Note = null);

    private sealed record UpdateDonationRecordHttpRequest(
        string DonorName,
        long TotalAmountVnd,
        int DonationCount,
        string? LastNote = null);
}
