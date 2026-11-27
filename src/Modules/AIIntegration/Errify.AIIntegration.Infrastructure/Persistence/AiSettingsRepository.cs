using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Errify.AIIntegration.Infrastructure.Persistence;

public sealed class AiSettingsRepository : IAiSettingsRepository
{
    private readonly AiIntegrationDbContext _dbContext;

    public AiSettingsRepository(AiIntegrationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<AiProviderConfiguration?> GetDefaultAsync(CancellationToken cancellationToken = default)
    {
        return _dbContext.AiProviderConfigurations
            .SingleOrDefaultAsync(x => x.Id == AiProviderConfiguration.DefaultId, cancellationToken);
    }

    public async Task UpsertAsync(AiProviderConfiguration configuration, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        if (_dbContext.Entry(configuration).State == EntityState.Detached)
        {
            bool exists = await _dbContext.AiProviderConfigurations
                .AsNoTracking()
                .AnyAsync(x => x.Id == configuration.Id, cancellationToken)
                .ConfigureAwait(false);

            if (!exists)
            {
                _dbContext.AiProviderConfigurations.Add(configuration);
            }
            else
            {
                _dbContext.AiProviderConfigurations.Update(configuration);
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
