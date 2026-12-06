using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Models;
using Errify.AIIntegration.Domain.Entities;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.AIIntegration.Application.Commands.RunAiPlayground;

public sealed record RunAiPlaygroundCommand(
    string Prompt,
    string? SystemPrompt = null,
    string? Provider = null,
    string? BaseUrl = null,
    string? ApiKey = null,
    string? Model = null) : IRequest<Result<AiPlaygroundResultDto>>;

public sealed class RunAiPlaygroundCommandHandler
    : IRequestHandler<RunAiPlaygroundCommand, Result<AiPlaygroundResultDto>>
{
    private readonly IAiRuntimeSettingsProvider _runtimeSettingsProvider;
    private readonly IAiProviderDiagnosticClient _diagnosticClient;

    public RunAiPlaygroundCommandHandler(
        IAiRuntimeSettingsProvider runtimeSettingsProvider,
        IAiProviderDiagnosticClient diagnosticClient)
    {
        _runtimeSettingsProvider = runtimeSettingsProvider;
        _diagnosticClient = diagnosticClient;
    }

    public async Task<Result<AiPlaygroundResultDto>> HandleAsync(
        RunAiPlaygroundCommand request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Prompt))
        {
            return Result.Failure<AiPlaygroundResultDto>(AiIntegrationErrors.PromptRequired);
        }

        EffectiveAiSettings effective = await _runtimeSettingsProvider
            .GetEffectiveSettingsAsync(cancellationToken)
            .ConfigureAwait(false);

        string provider = string.IsNullOrWhiteSpace(request.Provider) ? effective.Provider : request.Provider.Trim();
        string rawBaseUrl = string.IsNullOrWhiteSpace(request.BaseUrl) ? effective.BaseUrl : request.BaseUrl.Trim();
        string model = string.IsNullOrWhiteSpace(request.Model) ? effective.ChatModel : request.Model.Trim();

        string normalizedBaseUrl;
        try
        {
            normalizedBaseUrl = AiProviderConfiguration.NormalizeAndValidateBaseUrl(rawBaseUrl);
        }
        catch (DomainException ex)
        {
            return Result.Failure<AiPlaygroundResultDto>(ex.Error);
        }

        bool isCustomBaseUrl = !string.IsNullOrWhiteSpace(request.BaseUrl) &&
            !TestAiConnection.TestAiConnectionCommandHandler.IsSameOrigin(normalizedBaseUrl, effective.BaseUrl);
        if (isCustomBaseUrl && string.IsNullOrWhiteSpace(request.ApiKey))
        {
            return Result.Success(new AiPlaygroundResultDto(
                false,
                provider,
                model,
                0,
                null,
                "Vui lòng nhập API Key mới khi chạy Playground với BaseUrl khác cấu hình đang lưu."));
        }

        string apiKey = string.IsNullOrWhiteSpace(request.ApiKey) ? effective.ApiKey : request.ApiKey.Trim();

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return Result.Success(new AiPlaygroundResultDto(
                false,
                provider,
                model,
                0,
                null,
                "Chưa có API Key để gọi model AI."));
        }

        AiPlaygroundResultDto result = await _diagnosticClient
            .RunPlaygroundAsync(
                provider,
                normalizedBaseUrl,
                apiKey,
                model,
                request.SystemPrompt,
                request.Prompt.Trim(),
                cancellationToken)
            .ConfigureAwait(false);

        return Result.Success(result);
    }
}
