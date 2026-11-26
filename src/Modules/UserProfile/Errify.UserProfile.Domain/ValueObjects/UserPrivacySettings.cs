namespace Errify.UserProfile.Domain.ValueObjects;

public sealed record UserPrivacySettings
{
    public static readonly UserPrivacySettings Default = new(
        profilePublic: false,
        showFavoriteMistakes: false,
        showTitles: false,
        leaderboardOptIn: false);

    private UserPrivacySettings()
    {
    }

    public UserPrivacySettings(
        bool profilePublic,
        bool showFavoriteMistakes,
        bool showTitles,
        bool leaderboardOptIn)
    {
        ProfilePublic = profilePublic;
        ShowFavoriteMistakes = showFavoriteMistakes;
        ShowTitles = showTitles;
        LeaderboardOptIn = leaderboardOptIn;
    }

    public bool ProfilePublic { get; private set; }

    public bool ShowFavoriteMistakes { get; private set; }

    public bool ShowTitles { get; private set; }

    public bool LeaderboardOptIn { get; private set; }
}
