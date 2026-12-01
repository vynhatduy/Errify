using Errify.AIIntegration.Application.Commands.AiUsageAdmin;
using Errify.AIIntegration.Application.Models;
using Errify.AIIntegration.Application.Usage;
using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.Identity.Application.Queries.GetPublicUserIdentity;
using Errify.Identity.Application.Queries.ListAdminUsers;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Api.Endpoints;

internal static class AdminAiUsageEndpoints
{
    public static RouteGroupBuilder MapAdminAiUsageEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/v1/admin/ai-usage")
            .WithTags("Admin AI Usage")
            .RequireAuthorization("AdminOnly");

        group.MapGet("/policy", GetPolicyAsync);
        group.MapPut("/policy", UpdatePolicyAsync);
        group.MapGet("/summary", GetSummaryAsync);
        group.MapGet("/overrides", ListOverridesAsync);
        group.MapPut("/overrides", SetOverrideAsync);
        group.MapDelete("/overrides/{userId:guid}/{feature}", RemoveOverrideAsync);

        return group;
    }

    private static async Task<IResult> GetPolicyAsync(
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<AiUsagePolicyDto> result = await dispatcher.SendAsync(new GetAiUsagePolicyQuery(), cancellationToken);
        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status400BadRequest, "AI Usage Policy Error", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> UpdatePolicyAsync(
        UpdateAiUsagePolicyHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Guid? userId = httpContext.User.TryGetUserId(out Guid parsed) ? parsed : null;

        Result<AiUsagePolicyDto> result = await dispatcher.SendAsync(
            new UpdateAiUsagePolicyCommand(
                request.ChatInputPricePerMillionUsd,
                request.ChatOutputPricePerMillionUsd,
                request.TtsPricePerMillionCharsUsd,
                request.SttPricePerMinuteUsd,
                request.MonthlyBudgetUsd,
                request.BudgetEnforcement,
                request.AdminsExempt,
                request.TutorMaxCalls,
                request.TutorWindowMinutes,
                request.TtsMaxCalls,
                request.TtsWindowMinutes,
                request.SttMaxCalls,
                request.SttWindowMinutes,
                userId),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status422UnprocessableEntity, "Invalid AI Usage Policy", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> GetSummaryAsync(
        DateTimeOffset? from,
        DateTimeOffset? to,
        int? top,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<AiUsageSummaryDto> result = await dispatcher.SendAsync(
            new GetAiUsageSummaryQuery(from, to, top ?? 10),
            cancellationToken);

        if (result.IsFailure)
        {
            return ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status400BadRequest, "AI Usage Summary Error", httpContext);
        }

        var emailCache = new Dictionary<Guid, string?>();
        var users = new List<AiUserUsageDto>();
        foreach (AiUserUsageDto user in result.Value.TopUsers)
        {
            string? email = user.UserId is Guid id
                ? await ResolveEmailAsync(dispatcher, id, emailCache, cancellationToken)
                : null;
            users.Add(user with { Email = email });
        }

        return Results.Ok(result.Value with { TopUsers = users });
    }

    private static async Task<IResult> ListOverridesAsync(
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<AiUserLimitOverrideDto>> result = await dispatcher.SendAsync(
            new ListAiUserLimitOverridesQuery(),
            cancellationToken);

        if (result.IsFailure)
        {
            return ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status400BadRequest, "AI Override Error", httpContext);
        }

        var emailCache = new Dictionary<Guid, string?>();
        var items = new List<AiUserLimitOverrideDto>();
        foreach (AiUserLimitOverrideDto item in result.Value)
        {
            items.Add(item with { Email = await ResolveEmailAsync(dispatcher, item.UserId, emailCache, cancellationToken) });
        }

        return Results.Ok(items);
    }

    private static async Task<IResult> SetOverrideAsync(
        SetAiUserLimitOverrideHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        string email = (request.Email ?? string.Empty).Trim();
        Guid? userId = await FindUserIdByEmailAsync(dispatcher, email, cancellationToken);
        if (userId is null)
        {
            return ProblemResultMapper.ToProblem(
                AiUsageErrors.UserNotFound,
                StatusCodes.Status404NotFound,
                "User Not Found",
                httpContext);
        }

        Result<AiUserLimitOverrideDto> result = await dispatcher.SendAsync(
            new SetAiUserLimitOverrideCommand(userId.Value, request.Feature, request.MaxCalls, request.WindowMinutes),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status422UnprocessableEntity, "Invalid AI Override", httpContext)
            : Results.Ok(result.Value with { Email = email });
    }

    private static async Task<IResult> RemoveOverrideAsync(
        Guid userId,
        string feature,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result result = await dispatcher.SendAsync(
            new RemoveAiUserLimitOverrideCommand(userId, feature),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status404NotFound, "Override Not Found", httpContext)
            : Results.NoContent();
    }

    private static async Task<string?> ResolveEmailAsync(
        IDispatcher dispatcher,
        Guid userId,
        Dictionary<Guid, string?> cache,
        CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(userId, out string? cached))
        {
            return cached;
        }

        Result<PublicUserIdentityDto> identity = await dispatcher.SendAsync(
            new GetPublicUserIdentityQuery(userId, null, ViewerIsAdmin: true),
            cancellationToken);

        string? email = identity.IsSuccess ? identity.Value.EmailPreview : null;
        cache[userId] = email;
        return email;
    }

    private static async Task<Guid?> FindUserIdByEmailAsync(
        IDispatcher dispatcher,
        string email,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        Result<AdminUsersPageDto> page = await dispatcher.SendAsync(
            new ListAdminUsersQuery(email, 0, 20),
            cancellationToken);

        if (page.IsFailure)
        {
            return null;
        }

        AdminUserDto? match = page.Value.Users.FirstOrDefault(
            u => string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase));
        return match?.Id;
    }

    private sealed record UpdateAiUsagePolicyHttpRequest(
        decimal ChatInputPricePerMillionUsd,
        decimal ChatOutputPricePerMillionUsd,
        decimal TtsPricePerMillionCharsUsd,
        decimal SttPricePerMinuteUsd,
        decimal MonthlyBudgetUsd,
        string BudgetEnforcement,
        bool AdminsExempt,
        int TutorMaxCalls,
        int TutorWindowMinutes,
        int TtsMaxCalls,
        int TtsWindowMinutes,
        int SttMaxCalls,
        int SttWindowMinutes);

    private sealed record SetAiUserLimitOverrideHttpRequest(
        string? Email,
        string Feature,
        int MaxCalls,
        int WindowMinutes);
}
