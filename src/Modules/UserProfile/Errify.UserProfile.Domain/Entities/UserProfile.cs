using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;
using Errify.UserProfile.Domain.ValueObjects;

namespace Errify.UserProfile.Domain.Entities;

public sealed class UserProfile : AggregateRoot
{
    private UserProfile()
    {
    }

    private UserProfile(
        Guid userId,
        UserSettings settings,
        UserPrivacySettings privacySettings,
        DateTimeOffset now)
        : base(userId)
    {
        Settings = settings;
        PrivacySettings = privacySettings;
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
    }

    public UserSettings Settings { get; private set; } = UserSettings.Default;

    public UserPrivacySettings PrivacySettings { get; private set; } = UserPrivacySettings.Default;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static UserProfile CreateDefault(Guid userId, DateTimeOffset now)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException("UserProfile.InvalidUserId", "User Id cannot be empty.");
        }

        return new UserProfile(userId, UserSettings.Default, UserPrivacySettings.Default, now);
    }

    public void UpdateSettings(UserSettings settings, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Settings = settings;
        UpdatedAtUtc = now;
    }

    public void UpdatePrivacy(UserPrivacySettings privacySettings, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(privacySettings);
        PrivacySettings = privacySettings;
        UpdatedAtUtc = now;
    }
}
