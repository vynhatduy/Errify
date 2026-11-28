using Errify.UserProfile.Application.Abstractions;
using Errify.UserProfile.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Errify.UserProfile.Infrastructure.Persistence;

public sealed class DonationSettingsRepository : IDonationSettingsRepository
{
    private readonly UserProfileDbContext _dbContext;

    public DonationSettingsRepository(UserProfileDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<DonationSettings?> GetAsync(CancellationToken cancellationToken = default)
    {
        return _dbContext.DonationSettings
            .FirstOrDefaultAsync(x => x.Id == DonationSettings.FixedId, cancellationToken);
    }

    public async Task AddAsync(DonationSettings settings, CancellationToken cancellationToken = default)
    {
        await _dbContext.DonationSettings.AddAsync(settings, cancellationToken).ConfigureAwait(false);
    }
}
