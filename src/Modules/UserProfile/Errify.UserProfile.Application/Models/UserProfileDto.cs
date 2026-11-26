using Errify.UserProfile.Domain.Enums;
using UserProfileEntity = Errify.UserProfile.Domain.Entities.UserProfile;

namespace Errify.UserProfile.Application.Models;

public sealed record UserProfileDto(
    Guid UserId,
    UserSettingsDto Settings,
    UserPrivacySettingsDto PrivacySettings,
    DateTimeOffset UpdatedAtUtc)
{
    public static UserProfileDto FromEntity(UserProfileEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        return new UserProfileDto(
            entity.Id,
            new UserSettingsDto(
                entity.Settings.UiLanguage,
                entity.Settings.ExplanationLanguage,
                entity.Settings.ToneMode,
                entity.Settings.DifficultyPreset,
                entity.Settings.TimeZone),
            new UserPrivacySettingsDto(
                entity.PrivacySettings.ProfilePublic,
                entity.PrivacySettings.ShowFavoriteMistakes,
                entity.PrivacySettings.ShowTitles,
                entity.PrivacySettings.LeaderboardOptIn),
            entity.UpdatedAtUtc);
    }
}

public sealed record UserSettingsDto(
    string UiLanguage,
    string ExplanationLanguage,
    ToneMode ToneMode,
    DifficultyPreset DifficultyPreset,
    string TimeZone);

public sealed record UserPrivacySettingsDto(
    bool ProfilePublic,
    bool ShowFavoriteMistakes,
    bool ShowTitles,
    bool LeaderboardOptIn);
