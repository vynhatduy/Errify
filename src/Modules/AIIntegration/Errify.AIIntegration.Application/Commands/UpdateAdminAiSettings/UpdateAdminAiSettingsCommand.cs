using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Models;
using Errify.AIIntegration.Domain.Entities;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.AIIntegration.Application.Commands.UpdateAdminAiSettings;

public sealed record UpdateAdminAiSettingsCommand(
    bool UseRealAi,
    string Provider,
    string BaseUrl,
    string? NewApiKey,
    bool ClearApiKey,
    string ChatModel,
    string TtsModel,
    string SttModel,
    string DefaultVoice,
    Guid? UpdatedByUserId) : IRequest<Result<AdminAiSettingsDto>>;

public sealed class UpdateAdminAiSettingsCommandHandler
    : IRequestHandler<UpdateAdminAiSettingsCommand, Result<AdminAiSettingsDto>>
{
    private readonly IAiRuntimeSettingsProvider _runtimeSettingsProvider;
    private readonly IAiSecretProtector _secretProtector;
    private readonly TimeProvider _timeProvider;
    private readonly IAiSettingsRepository? _repository;

    public UpdateAdminAiSettingsCommandHandler(
        IAiRuntimeSettingsProvider runtimeSettingsProvider,
        IAiSecretProtector secretProtector,
        TimeProvider timeProvider,
        IAiSettingsRepository? repository = null)
    {
        _runtimeSettingsProvider = runtimeSettingsProvider;
        _secretProtector = secretProtector;
        _timeProvider = timeProvider;
        _repository = repository;
    }

    public async Task<Result<AdminAiSettingsDto>> HandleAsync(
        UpdateAdminAiSettingsCommand request,
        CancellationToken cancellationToken = default)
    {
        if (_repository is null)
        {
            return Result.Failure<AdminAiSettingsDto>(AiIntegrationErrors.PersistenceUnavailable);
        }

        AiProviderConfiguration? existing = await _repository.GetDefaultAsync(cancellationToken).ConfigureAwait(false);
        EffectiveAiSettings envFallback = _runtimeSettingsProvider.GetEnvironmentFallbackSettings();

        string? encryptedKey;
        string? apiKeyHint;
        bool hasAnyEffectiveKey;

        if (request.ClearApiKey)
        {
            encryptedKey = null;
            apiKeyHint = null;
            hasAnyEffectiveKey = !string.IsNullOrWhiteSpace(envFallback.ApiKey);
        }
        else if (!string.IsNullOrWhiteSpace(request.NewApiKey))
        {
            string trimmedKey = request.NewApiKey.Trim();
            encryptedKey = _secretProtector.Encrypt(trimmedKey);
            apiKeyHint = _secretProtector.CreateHint(trimmedKey);
            hasAnyEffectiveKey = true;
        }
        else
        {
            encryptedKey = existing?.EncryptedApiKey;
            apiKeyHint = existing?.ApiKeyHint;
            hasAnyEffectiveKey = !string.IsNullOrWhiteSpace(encryptedKey) || !string.IsNullOrWhiteSpace(envFallback.ApiKey);
        }

        if (request.UseRealAi && !hasAnyEffectiveKey)
        {
            return Result.Failure<AdminAiSettingsDto>(AiIntegrationErrors.ApiKeyRequired);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();

        try
        {
            AiProviderConfiguration config;
            if (existing is null)
            {
                config = AiProviderConfiguration.CreateDefault(
                    request.UseRealAi,
                    request.Provider,
                    request.BaseUrl,
                    encryptedKey,
                    apiKeyHint,
                    request.ChatModel,
                    request.TtsModel,
                    request.SttModel,
                    request.DefaultVoice,
                    now,
                    request.UpdatedByUserId);
            }
            else
            {
                existing.Update(
                    request.UseRealAi,
                    request.Provider,
                    request.BaseUrl,
                    encryptedKey,
                    apiKeyHint,
                    request.ChatModel,
                    request.TtsModel,
                    request.SttModel,
                    request.DefaultVoice,
                    now,
                    request.UpdatedByUserId);
                config = existing;
            }

            await _repository.UpsertAsync(config, cancellationToken).ConfigureAwait(false);
            _runtimeSettingsProvider.Invalidate();
            await _runtimeSettingsProvider.GetEffectiveSettingsAsync(cancellationToken).ConfigureAwait(false);

            bool hasSavedKey = !string.IsNullOrWhiteSpace(config.EncryptedApiKey);
            return Result.Success(new AdminAiSettingsDto(
                config.UseRealAi,
                config.Provider,
                config.BaseUrl,
                hasSavedKey,
                hasSavedKey ? _secretProtector.Mask(config.ApiKeyHint) : null,
                config.ChatModel,
                config.TtsModel,
                config.SttModel,
                config.DefaultVoice,
                "Database",
                config.UpdatedAtUtc));
        }
        catch (DomainException ex)
        {
            return Result.Failure<AdminAiSettingsDto>(ex.Error);
        }
    }
}
