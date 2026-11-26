using Errify.Identity.Contracts;
using Errify.SharedKernel.Exceptions;
using Errify.UserProfile.Application.Abstractions;
using Errify.UserProfile.Application.IntegrationEvents;
using Errify.UserProfile.Domain.Entities;
using Errify.UserProfile.Domain.Enums;
using Errify.UserProfile.Domain.ValueObjects;
using FluentAssertions;
using NSubstitute;
using UserProfileEntity = Errify.UserProfile.Domain.Entities.UserProfile;

namespace Errify.Tests.Unit.UserProfile;

[Trait("Category", "Unit")]
[Trait("Invariant", "INV-09")]
public sealed class UserProfileDomainTests
{
    [Fact]
    public void CreateDefault_ShouldInitializeVietnameseDefaultsAndAllPrivacyFlagsFalse()
    {
        var userId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var now = new DateTimeOffset(2026, 11, 26, 15, 0, 0, TimeSpan.Zero);

        UserProfileEntity profile = UserProfileEntity.CreateDefault(userId, now);

        profile.Id.Should().Be(userId);
        profile.Settings.UiLanguage.Should().Be("vi");
        profile.Settings.ExplanationLanguage.Should().Be("vi");
        profile.Settings.ToneMode.Should().Be(ToneMode.Gentle);
        profile.Settings.DifficultyPreset.Should().Be(DifficultyPreset.Easy);
        profile.Settings.TimeZone.Should().Be("Asia/Ho_Chi_Minh");

        // INV-09: All privacy opt-in flags MUST default to false
        profile.PrivacySettings.ProfilePublic.Should().BeFalse();
        profile.PrivacySettings.ShowFavoriteMistakes.Should().BeFalse();
        profile.PrivacySettings.ShowTitles.Should().BeFalse();
        profile.PrivacySettings.LeaderboardOptIn.Should().BeFalse();

        profile.CreatedAtUtc.Should().Be(now);
        profile.UpdatedAtUtc.Should().Be(now);
    }

    [Fact]
    public void UpdateSettings_WithInvalidTimeZone_ShouldThrowDomainException()
    {
        var userId = Guid.NewGuid();
        var now = new DateTimeOffset(2026, 11, 26, 15, 0, 0, TimeSpan.Zero);
        UserProfileEntity profile = UserProfileEntity.CreateDefault(userId, now);

        Action act = () => profile.UpdateSettings(
            new UserSettings("en", "vi", ToneMode.Direct, DifficultyPreset.Medium, "Mars/Olympus_Mons"),
            now.AddMinutes(1));

        DomainException ex = act.Should().Throw<DomainException>().Which;
        ex.ErrorCode.Should().Be("UserProfile.InvalidTimeZone");
    }

    [Fact]
    public void UpdateSettings_AndUpdatePrivacy_ShouldMutateStateDeterministically()
    {
        var userId = Guid.NewGuid();
        var createdAt = new DateTimeOffset(2026, 11, 26, 15, 0, 0, TimeSpan.Zero);
        var updatedAt = createdAt.AddMinutes(5);
        UserProfileEntity profile = UserProfileEntity.CreateDefault(userId, createdAt);

        profile.UpdateSettings(
            new UserSettings("en", "en", ToneMode.Humorous, DifficultyPreset.Hard, "UTC"),
            updatedAt);
        profile.UpdatePrivacy(
            new UserPrivacySettings(true, false, true, true),
            updatedAt.AddMinutes(1));

        profile.Settings.UiLanguage.Should().Be("en");
        profile.Settings.ExplanationLanguage.Should().Be("en");
        profile.Settings.ToneMode.Should().Be(ToneMode.Humorous);
        profile.Settings.DifficultyPreset.Should().Be(DifficultyPreset.Hard);
        profile.Settings.TimeZone.Should().Be("UTC");

        profile.PrivacySettings.ProfilePublic.Should().BeTrue();
        profile.PrivacySettings.ShowFavoriteMistakes.Should().BeFalse();
        profile.PrivacySettings.ShowTitles.Should().BeTrue();
        profile.PrivacySettings.LeaderboardOptIn.Should().BeTrue();
        profile.UpdatedAtUtc.Should().Be(updatedAt.AddMinutes(1));
    }

    [Fact]
    public async Task UserRegisteredIntegrationEventHandler_WhenProfileAlreadyExists_ShouldSkipCreation()
    {
        var userId = Guid.NewGuid();
        var now = new DateTimeOffset(2026, 11, 26, 15, 0, 0, TimeSpan.Zero);
        var existingProfile = UserProfileEntity.CreateDefault(userId, now.AddDays(-1));

        IUserProfileRepository repository = Substitute.For<IUserProfileRepository>();
        IUserProfileUnitOfWork unitOfWork = Substitute.For<IUserProfileUnitOfWork>();
        repository.FindByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns(existingProfile);

        var handler = new UserRegisteredIntegrationEventHandler(repository, unitOfWork);

        await handler.HandleAsync(
            new UserRegisteredIntegrationEvent(Guid.NewGuid(), userId, now),
            CancellationToken.None);

        await repository.DidNotReceive().AddAsync(Arg.Any<UserProfileEntity>(), Arg.Any<CancellationToken>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
