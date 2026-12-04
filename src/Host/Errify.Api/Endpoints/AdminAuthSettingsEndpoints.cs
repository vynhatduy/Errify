using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.Identity.Application;
using Errify.Identity.Application.Commands.TestAdminSmtpEmail;
using Errify.Identity.Application.Commands.UpdateAdminAuthSettings;
using Errify.Identity.Application.Models;
using Errify.Identity.Application.Queries.GetAdminAuthSettings;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Api.Endpoints;

internal static class AdminAuthSettingsEndpoints
{
    public static RouteGroupBuilder MapAdminAuthSettingsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/v1/admin/auth-settings")
            .WithTags("Admin Auth Settings")
            .RequireAuthorization("AdminOnly");

        group.MapGet("/", GetAsync);
        group.MapPut("/", UpdateAsync);
        group.MapPost("/test-email", TestEmailAsync);

        return group;
    }

    private static async Task<IResult> GetAsync(
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<AdminAuthSettingsDto> result = await dispatcher
            .SendAsync(new GetAdminAuthSettingsQuery(), cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status400BadRequest, "Auth Settings Error", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> UpdateAsync(
        UpdateAdminAuthSettingsHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Guid adminUserId = httpContext.User.TryGetUserId(out Guid parsedId) ? parsedId : Guid.Empty;

        Result<AdminAuthSettingsDto> result = await dispatcher.SendAsync(
            new UpdateAdminAuthSettingsCommand(
                request.RequireEmailVerification,
                request.SmtpHost ?? string.Empty,
                request.SmtpPort is > 0 and <= 65535 ? request.SmtpPort : 587,
                request.SmtpUseSsl,
                request.SmtpUsername ?? string.Empty,
                request.SmtpPassword,
                request.ClearSmtpPassword,
                request.SmtpFromEmail ?? string.Empty,
                request.SmtpFromName ?? "Errify",
                adminUserId),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status422UnprocessableEntity, "Invalid Auth Settings", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> TestEmailAsync(
        TestSmtpEmailHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await dispatcher.SendAsync(
            new TestAdminSmtpEmailCommand(request.TargetEmail ?? string.Empty),
            cancellationToken);

        if (result.IsFailure)
        {
            int statusCode = result.Error == IdentityErrors.SmtpNotConfigured
                ? StatusCodes.Status400BadRequest
                : StatusCodes.Status502BadGateway;
            return ProblemResultMapper.ToProblem(result.Error, statusCode, "SMTP Test Failed", httpContext);
        }

        return Results.Ok(new { Sent = true });
    }

    private sealed record UpdateAdminAuthSettingsHttpRequest(
        bool RequireEmailVerification,
        string? SmtpHost,
        int SmtpPort,
        bool SmtpUseSsl,
        string? SmtpUsername,
        string? SmtpPassword,
        bool ClearSmtpPassword,
        string? SmtpFromEmail,
        string? SmtpFromName);

    private sealed record TestSmtpEmailHttpRequest(string? TargetEmail);
}
