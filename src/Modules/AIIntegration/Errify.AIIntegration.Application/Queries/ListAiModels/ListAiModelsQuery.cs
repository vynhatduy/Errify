using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Models;
using Errify.AIIntegration.Domain.Entities;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.AIIntegration.Application.Queries.ListAiModels;

public sealed record ListAiModelsQuery(
    string? Provider = null,
    string? BaseUrl = null,
    string? ApiKey = null) : IRequest<Result<AiProviderModelsResultDto>>;

public sealed class ListAiModelsQueryHandler
    : IRequestHandler<ListAiModelsQuery, Result<AiProviderModelsResultDto>>
{
    private readonly IAiRuntimeSettingsProvider _runtimeSettingsProvider;
    private readonly IAiProviderDiagnosticClient _diagnosticClient;

    public ListAiModelsQueryHandler(
        IAiRuntimeSettingsProvider runtimeSettingsProvider,
        IAiProviderDiagnosticClient diagnosticClient)
    {
        _runtimeSettingsProvider = runtimeSettingsProvider;
        _diagnosticClient = diagnosticClient;
    }

    public async Task<Result<AiProviderModelsResultDto>> HandleAsync(
        ListAiModelsQuery request,
        CancellationToken cancellationToken = default)
    {
        EffectiveAiSettings effective = await _runtimeSettingsProvider
            .GetEffectiveSettingsAsync(cancellationToken)
            .ConfigureAwait(false);

        string provider = string.IsNullOrWhiteSpace(request.Provider) ? effective.Provider : request.Provider.Trim();
        string rawBaseUrl = string.IsNullOrWhiteSpace(request.BaseUrl) ? effective.BaseUrl : request.BaseUrl.Trim();

        string normalizedBaseUrl;
        try
        {
            normalizedBaseUrl = AiProviderConfiguration.NormalizeAndValidateBaseUrl(rawBaseUrl);
        }
        catch (DomainException ex)
        {
            return Result.Failure<AiProviderModelsResultDto>(ex.Error);
        }

        bool isCustomBaseUrl = !string.IsNullOrWhiteSpace(request.BaseUrl) &&
            !Commands.TestAiConnection.TestAiConnectionCommandHandler.IsSameOrigin(normalizedBaseUrl, effective.BaseUrl);
        if (isCustomBaseUrl && string.IsNullOrWhiteSpace(request.ApiKey))
        {
            return Result.Success(new AiProviderModelsResultDto(
                provider,
                [],
                false,
                "Vui lòng nhập API Key mới khi lấy danh sách model từ BaseUrl khác cấu hình đang lưu."));
        }

        string apiKey = string.IsNullOrWhiteSpace(request.ApiKey) ? effective.ApiKey : request.ApiKey.Trim();

        AiProviderModelsResultDto result = await _diagnosticClient
            .ListModelsAsync(provider, normalizedBaseUrl, apiKey, cancellationToken)
            .ConfigureAwait(false);

        return Result.Success(result);
    }
}
