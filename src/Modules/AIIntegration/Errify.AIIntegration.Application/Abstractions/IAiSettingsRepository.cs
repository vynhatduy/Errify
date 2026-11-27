using Errify.AIIntegration.Domain.Entities;

namespace Errify.AIIntegration.Application.Abstractions;

public interface IAiSettingsRepository
{
    Task<AiProviderConfiguration?> GetDefaultAsync(CancellationToken cancellationToken = default);

    Task UpsertAsync(AiProviderConfiguration configuration, CancellationToken cancellationToken = default);
}
