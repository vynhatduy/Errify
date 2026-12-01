using Errify.AIIntegration.Application.Commands.RunAiPlayground;
using Errify.AIIntegration.Application.Commands.TestAiConnection;
using Errify.AIIntegration.Application.Commands.TestAiTts;
using Errify.AIIntegration.Application.Commands.UpdateAdminAiSettings;
using Errify.AIIntegration.Application.Models;
using Errify.AIIntegration.Application.Queries.GetAdminAiSettings;
using Errify.AIIntegration.Application.Queries.ListAiModels;
using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Api.Endpoints;

internal static class AdminAiSettingsEndpoints
{
    public static RouteGroupBuilder MapAdminAiSettingsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/v1/admin/ai-settings")
            .WithTags("Admin AI Settings")
            .RequireAuthorization("AdminOnly");

        group.MapGet("/", GetAsync);
        group.MapPut("/", UpdateAsync);
        group.MapPost("/test", TestConnectionAsync);
        group.MapPost("/test-tts", TestTtsAsync);
        group.MapPost("/models", ListModelsAsync);
        group.MapPost("/playground", RunPlaygroundAsync);

        return group;
    }

    private static async Task<IResult> GetAsync(
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<AdminAiSettingsDto> result = await dispatcher
            .SendAsync(new GetAdminAiSettingsQuery(), cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status400BadRequest, "AI Settings Error", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> UpdateAsync(
        UpdateAdminAiSettingsHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Guid? userId = httpContext.User.TryGetUserId(out Guid parsedUserId) ? parsedUserId : null;

        Result<AdminAiSettingsDto> result = await dispatcher.SendAsync(
            new UpdateAdminAiSettingsCommand(
                request.UseRealAi,
                request.Provider,
                request.BaseUrl,
                request.NewApiKey,
                request.ClearApiKey,
                request.ChatModel,
                request.TtsModel,
                request.SttModel,
                request.DefaultVoice,
                userId),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status422UnprocessableEntity, "Invalid AI Settings", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> TestConnectionAsync(
        TestAiConnectionHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<AiConnectionTestResultDto> result = await dispatcher.SendAsync(
            new TestAiConnectionCommand(
                request.Provider,
                request.BaseUrl,
                request.ApiKey,
                request.Model),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status422UnprocessableEntity, "Invalid AI Connection Request", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> TestTtsAsync(
        TestAiTtsHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<AiTtsTestResultDto> result = await dispatcher.SendAsync(
            new TestAiTtsCommand(
                request.Text,
                request.Voice,
                request.UseRealAi,
                request.Provider,
                request.BaseUrl,
                request.ApiKey,
                request.TtsModel),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status422UnprocessableEntity, "Invalid AI TTS Test Request", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> ListModelsAsync(
        ListAiModelsHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<AiProviderModelsResultDto> result = await dispatcher.SendAsync(
            new ListAiModelsQuery(
                request.Provider,
                request.BaseUrl,
                request.ApiKey),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status422UnprocessableEntity, "Invalid Model Discovery Request", httpContext)
            : Results.Ok(result.Value);
    }

    private static async Task<IResult> RunPlaygroundAsync(
        RunAiPlaygroundHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        Result<AiPlaygroundResultDto> result = await dispatcher.SendAsync(
            new RunAiPlaygroundCommand(
                request.Prompt,
                request.SystemPrompt,
                request.Provider,
                request.BaseUrl,
                request.ApiKey,
                request.Model),
            cancellationToken);

        return result.IsFailure
            ? ProblemResultMapper.ToProblem(result.Error, StatusCodes.Status422UnprocessableEntity, "Invalid Playground Request", httpContext)
            : Results.Ok(result.Value);
    }

    private sealed record UpdateAdminAiSettingsHttpRequest(
        bool UseRealAi,
        string Provider,
        string BaseUrl,
        string? NewApiKey = null,
        bool ClearApiKey = false,
        string ChatModel = "gpt-4o-mini",
        string TtsModel = "tts-1",
        string SttModel = "whisper-1",
        string DefaultVoice = "alloy");

    private sealed record TestAiConnectionHttpRequest(
        string? Provider = null,
        string? BaseUrl = null,
        string? ApiKey = null,
        string? Model = null);

    private sealed record TestAiTtsHttpRequest(
        string Text,
        string? Voice = null,
        bool? UseRealAi = null,
        string? Provider = null,
        string? BaseUrl = null,
        string? ApiKey = null,
        string? TtsModel = null);

    private sealed record ListAiModelsHttpRequest(
        string? Provider = null,
        string? BaseUrl = null,
        string? ApiKey = null);

    private sealed record RunAiPlaygroundHttpRequest(
        string Prompt,
        string? SystemPrompt = null,
        string? Provider = null,
        string? BaseUrl = null,
        string? ApiKey = null,
        string? Model = null);
}
