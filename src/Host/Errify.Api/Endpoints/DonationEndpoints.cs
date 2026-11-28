using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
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

        RouteGroupBuilder adminGroup = endpoints.MapGroup("/api/v1/admin/donation-settings")
            .WithTags("Admin Donation Settings")
            .RequireAuthorization("AdminOnly");

        adminGroup.MapGet("/", GetAdminAsync);
        adminGroup.MapPut("/", UpdateAdminAsync);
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

    private sealed record UpdateDonationSettingsHttpRequest(
        bool IsEnabled,
        string BankName,
        string AccountNumber,
        string? AccountHolder = null,
        string? QrImageUrl = null,
        string? Message = null);
}
