using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Models;
using Errify.AIIntegration.Domain.Entities;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.AIIntegration.Application.Commands.TestAiConnection;

public sealed record TestAiConnectionCommand(
    string? Provider = null,
    string? BaseUrl = null,
    string? ApiKey = null,
    string? Model = null) : IRequest<Result<AiConnectionTestResultDto>>;

public sealed class TestAiConnectionCommandHandler
    : IRequestHandler<TestAiConnectionCommand, Result<AiConnectionTestResultDto>>
{
    private readonly IAiRuntimeSettingsProvider _runtimeSettingsProvider;
    private readonly IAiProviderDiagnosticClient _diagnosticClient;

    public TestAiConnectionCommandHandler(
        IAiRuntimeSettingsProvider runtimeSettingsProvider,
        IAiProviderDiagnosticClient diagnosticClient)
    {
        _runtimeSettingsProvider = runtimeSettingsProvider;
        _diagnosticClient = diagnosticClient;
    }

    public async Task<Result<AiConnectionTestResultDto>> HandleAsync(
        TestAiConnectionCommand request,
        CancellationToken cancellationToken = default)
    {
        EffectiveAiSettings effective = await _runtimeSettingsProvider
            .GetEffectiveSettingsAsync(cancellationToken)
            .ConfigureAwait(false);

        string provider = string.IsNullOrWhiteSpace(request.Provider) ? effective.Provider : request.Provider.Trim();
        string rawBaseUrl = string.IsNullOrWhiteSpace(request.BaseUrl) ? effective.BaseUrl : request.BaseUrl.Trim();
        string model = string.IsNullOrWhiteSpace(request.Model) ? effective.ChatModel : request.Model.Trim();
        string apiKey = string.IsNullOrWhiteSpace(request.ApiKey) ? effective.ApiKey : request.ApiKey.Trim();

        string normalizedBaseUrl;
        try
        {
            normalizedBaseUrl = AiProviderConfiguration.NormalizeAndValidateBaseUrl(rawBaseUrl);
        }
        catch (DomainException ex)
        {
            return Result.Failure<AiConnectionTestResultDto>(ex.Error);
        }

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return Result.Success(new AiConnectionTestResultDto(
                false,
                provider,
                model,
                0,
                null,
                "Chưa có API Key để kiểm tra kết nối."));
        }

        AiConnectionTestResultDto result = await _diagnosticClient
            .TestConnectionAsync(provider, normalizedBaseUrl, apiKey, model, cancellationToken)
            .ConfigureAwait(false);

        return Result.Success(result);
    }
}
