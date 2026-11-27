using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Models;
using Errify.AIIntegration.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.AIIntegration.Application.Queries.GetAdminAiSettings;

public sealed record GetAdminAiSettingsQuery : IRequest<Result<AdminAiSettingsDto>>;

public sealed class GetAdminAiSettingsQueryHandler
    : IRequestHandler<GetAdminAiSettingsQuery, Result<AdminAiSettingsDto>>
{
    private readonly IAiRuntimeSettingsProvider _runtimeSettingsProvider;
    private readonly IAiSecretProtector _secretProtector;
    private readonly IAiSettingsRepository? _repository;

    public GetAdminAiSettingsQueryHandler(
        IAiRuntimeSettingsProvider runtimeSettingsProvider,
        IAiSecretProtector secretProtector,
        IAiSettingsRepository? repository = null)
    {
        _runtimeSettingsProvider = runtimeSettingsProvider;
        _secretProtector = secretProtector;
        _repository = repository;
    }

    public async Task<Result<AdminAiSettingsDto>> HandleAsync(
        GetAdminAiSettingsQuery request,
        CancellationToken cancellationToken = default)
    {
        if (_repository is not null)
        {
            AiProviderConfiguration? saved = await _repository.GetDefaultAsync(cancellationToken).ConfigureAwait(false);
            if (saved is not null)
            {
                bool hasSavedKey = !string.IsNullOrWhiteSpace(saved.EncryptedApiKey);
                string? maskedSaved = hasSavedKey ? _secretProtector.Mask(saved.ApiKeyHint) : null;

                return Result.Success(new AdminAiSettingsDto(
                    saved.UseRealAi,
                    saved.Provider,
                    saved.BaseUrl,
                    hasSavedKey,
                    maskedSaved,
                    saved.ChatModel,
                    saved.TtsModel,
                    saved.SttModel,
                    saved.DefaultVoice,
                    "Database",
                    saved.UpdatedAtUtc));
            }
        }

        EffectiveAiSettings fallback = _runtimeSettingsProvider.GetEnvironmentFallbackSettings();
        bool hasEnvKey = !string.IsNullOrWhiteSpace(fallback.ApiKey);

        return Result.Success(new AdminAiSettingsDto(
            fallback.UseRealAi,
            fallback.Provider,
            fallback.BaseUrl,
            hasEnvKey,
            hasEnvKey ? _secretProtector.Mask(_secretProtector.CreateHint(fallback.ApiKey)) : null,
            fallback.ChatModel,
            fallback.TtsModel,
            fallback.SttModel,
            fallback.DefaultVoice,
            "Environment",
            null));
    }
}
