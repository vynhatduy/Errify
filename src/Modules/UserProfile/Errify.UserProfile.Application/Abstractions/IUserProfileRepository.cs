using UserProfileEntity = Errify.UserProfile.Domain.Entities.UserProfile;

namespace Errify.UserProfile.Application.Abstractions;

public interface IUserProfileRepository
{
    Task<UserProfileEntity?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);

    Task AddAsync(UserProfileEntity profile, CancellationToken cancellationToken = default);
}
