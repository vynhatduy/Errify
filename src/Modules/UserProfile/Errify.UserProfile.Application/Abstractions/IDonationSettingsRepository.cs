using Errify.UserProfile.Domain.Entities;

namespace Errify.UserProfile.Application.Abstractions;

public interface IDonationSettingsRepository
{
    Task<DonationSettings?> GetAsync(CancellationToken cancellationToken = default);

    Task AddAsync(DonationSettings settings, CancellationToken cancellationToken = default);
}
