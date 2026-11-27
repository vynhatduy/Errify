using Errify.AIIntegration.Application.Models;

namespace Errify.AIIntegration.Application.Abstractions;

public interface IAiRuntimeSettingsProvider
{
    EffectiveAiSettings GetEnvironmentFallbackSettings();

    EffectiveAiSettings GetCurrentSnapshot();

    Task<EffectiveAiSettings> GetEffectiveSettingsAsync(CancellationToken cancellationToken = default);

    void Invalidate();
}
