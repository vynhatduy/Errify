using Errify.UserProfile.Application.Abstractions;
using Errify.UserProfile.Contracts;
using UserProfileEntity = Errify.UserProfile.Domain.Entities.UserProfile;

namespace Errify.UserProfile.Infrastructure.Contracts;

public sealed class UserProfileGateway : IUserProfileGateway
{
    private readonly IUserProfileRepository _repository;

    public UserProfileGateway(IUserProfileRepository repository)
    {
        _repository = repository;
    }

    public async Task<UserTutorPreferencesContract> GetTutorPreferencesAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        UserProfileEntity? profile = await _repository
            .FindByUserIdAsync(userId, cancellationToken)
            .ConfigureAwait(false);

        if (profile is null)
        {
            return new UserTutorPreferencesContract("Gentle", "vi", "vi");
        }

        return new UserTutorPreferencesContract(
            profile.Settings.ToneMode.ToString(),
            profile.Settings.ExplanationLanguage,
            profile.Settings.UiLanguage);
    }
}
