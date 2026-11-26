namespace Errify.UserProfile.Contracts;

public sealed record UserTutorPreferencesContract(
    string ToneMode,
    string ExplanationLanguage,
    string UiLanguage);

public interface IUserProfileGateway
{
    Task<UserTutorPreferencesContract> GetTutorPreferencesAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
