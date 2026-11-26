using Errify.Gamification.Application.Abstractions;
using Errify.Gamification.Application.IntegrationEvents;
using Errify.Gamification.Application.Models;
using Errify.Gamification.Application.Queries.GetMyGamificationProfile;
using Errify.Gamification.Domain.Entities;
using Errify.Learning.Contracts;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Results;
using FluentAssertions;
using NSubstitute;

namespace Errify.Tests.Unit.Gamification;

[Trait("Category", "Unit")]
[Trait("Invariant", "INV-10")]
public sealed class GamificationDomainAndApplicationTests
{
    [Fact]
    public void UpdateStreak_FirstActivity_SameDay_NextDay_And_GapOverOneDay_ShouldCalculateAccurately()
    {
        var day1Morning = new DateTimeOffset(2026, 11, 26, 8, 0, 0, TimeSpan.Zero);
        GamificationProfile profile = GamificationProfile.Create(Guid.NewGuid(), Guid.NewGuid(), day1Morning);

        // First activity sets streak to 1
        profile.UpdateStreak(day1Morning);
        profile.CurrentStreak.Should().Be(1);
        profile.HighestStreak.Should().Be(1);
        profile.LastActiveDateUtc.Should().Be(day1Morning);

        // Same UTC calendar day later -> streak remains 1
        DateTimeOffset day1Night = new(2026, 11, 26, 23, 59, 0, TimeSpan.Zero);
        profile.UpdateStreak(day1Night);
        profile.CurrentStreak.Should().Be(1);
        profile.HighestStreak.Should().Be(1);

        // Next UTC calendar day (1 minute after midnight) -> streak increments to 2
        DateTimeOffset day2Early = new(2026, 11, 27, 0, 1, 0, TimeSpan.Zero);
        profile.UpdateStreak(day2Early);
        profile.CurrentStreak.Should().Be(2);
        profile.HighestStreak.Should().Be(2);

        // Day 3 -> streak increments to 3
        DateTimeOffset day3 = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
        profile.UpdateStreak(day3);
        profile.CurrentStreak.Should().Be(3);
        profile.HighestStreak.Should().Be(3);

        // Skip Day 4 (gap > 1 day) -> Day 5 resets CurrentStreak to 1, preserves HighestStreak = 3
        DateTimeOffset day5 = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);
        profile.UpdateStreak(day5);
        profile.CurrentStreak.Should().Be(1);
        profile.HighestStreak.Should().Be(3);
        profile.LastActiveDateUtc.Should().Be(day5);
    }

    [Fact]
    public void UpdateStreak_AcrossMonthAndYearBoundary_AndOutOfOrderPastTimestamp_ShouldBehaveCorrectly()
    {
        var dec31 = new DateTimeOffset(2026, 12, 31, 22, 0, 0, TimeSpan.Zero);
        GamificationProfile profile = GamificationProfile.Create(Guid.NewGuid(), Guid.NewGuid(), dec31);

        profile.UpdateStreak(dec31);
        profile.CurrentStreak.Should().Be(1);

        // Jan 1 next year -> consecutive day!
        var jan1 = new DateTimeOffset(2027, 1, 1, 1, 0, 0, TimeSpan.Zero);
        profile.UpdateStreak(jan1);
        profile.CurrentStreak.Should().Be(2);
        profile.HighestStreak.Should().Be(2);

        // Out-of-order past timestamp must not corrupt streak
        var olderTimestamp = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);
        profile.UpdateStreak(olderTimestamp);
        profile.CurrentStreak.Should().Be(2);
        profile.HighestStreak.Should().Be(2);
        profile.LastActiveDateUtc.Should().Be(jan1);
    }

    [Fact]
    public void AwardXp_ShouldAddPoints_AndRejectNegativePoints()
    {
        var now = new DateTimeOffset(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);
        GamificationProfile profile = GamificationProfile.Create(Guid.NewGuid(), Guid.NewGuid(), now);

        profile.AwardXp(30, now);
        profile.TotalXp.Should().Be(30);

        Action negativeAct = () => profile.AwardXp(-5, now);
        negativeAct.Should().Throw<DomainException>().Where(e => e.Error.Code == "Gamification.InvalidXpAmount");
    }

    [Fact]
    public async Task LearningSessionCompletedHandler_ShouldCreateAndUpdateProfileAcrossDaysViaTimeProvider()
    {
        Guid userId = Guid.NewGuid();
        var day1 = new DateTimeOffset(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(day1);

        IGamificationProfileRepository repository = Substitute.For<IGamificationProfileRepository>();
        IGamificationUnitOfWork unitOfWork = Substitute.For<IGamificationUnitOfWork>();

        GamificationProfile? storedProfile = null;
        repository.FindByUserIdAsync(userId, Arg.Any<CancellationToken>())
            .Returns(_ => storedProfile);
        repository.AddAsync(Arg.Do<GamificationProfile>(p => storedProfile = p), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var handler = new LearningSessionCompletedIntegrationEventHandler(repository, unitOfWork, timeProvider);

        // Day 1: complete session with Score 2 -> 20 XP, Streak 1
        await handler.HandleAsync(
            new LearningSessionCompletedIntegrationEvent(Guid.NewGuid(), Guid.NewGuid(), userId, Score: 2, TotalQuestions: 3, day1),
            CancellationToken.None);

        storedProfile.Should().NotBeNull();
        storedProfile!.TotalXp.Should().Be(20);
        storedProfile.CurrentStreak.Should().Be(1);
        storedProfile.HighestStreak.Should().Be(1);

        // Day 2: complete session with Score 3 -> 50 XP, Streak 2
        DateTimeOffset day2 = day1.AddDays(1);
        timeProvider.SetUtcNow(day2);
        await handler.HandleAsync(
            new LearningSessionCompletedIntegrationEvent(Guid.NewGuid(), Guid.NewGuid(), userId, Score: 3, TotalQuestions: 3, day2),
            CancellationToken.None);

        storedProfile.TotalXp.Should().Be(50);
        storedProfile.CurrentStreak.Should().Be(2);
        storedProfile.HighestStreak.Should().Be(2);

        // Day 4: gap -> 60 XP, CurrentStreak reset to 1, HighestStreak remains 2
        DateTimeOffset day4 = day1.AddDays(3);
        timeProvider.SetUtcNow(day4);
        await handler.HandleAsync(
            new LearningSessionCompletedIntegrationEvent(Guid.NewGuid(), Guid.NewGuid(), userId, Score: 1, TotalQuestions: 2, day4),
            CancellationToken.None);

        storedProfile.TotalXp.Should().Be(60);
        storedProfile.CurrentStreak.Should().Be(1);
        storedProfile.HighestStreak.Should().Be(2);
        await unitOfWork.Received(3).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetMyGamificationProfileQueryHandler_WhenMissing_ShouldReturnZeroedDefaults()
    {
        Guid userId = Guid.NewGuid();
        IGamificationProfileRepository repository = Substitute.For<IGamificationProfileRepository>();
        repository.FindByUserIdReadOnlyAsync(userId, Arg.Any<CancellationToken>())
            .Returns((GamificationProfile?)null);

        var handler = new GetMyGamificationProfileQueryHandler(repository);
        Result<GamificationProfileDto> result = await handler.HandleAsync(
            new GetMyGamificationProfileQuery(userId),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.UserId.Should().Be(userId);
        result.Value.TotalXp.Should().Be(0);
        result.Value.CurrentStreak.Should().Be(0);
        result.Value.HighestStreak.Should().Be(0);
        result.Value.LastActiveDateUtc.Should().BeNull();
    }

    private sealed class MutableFakeTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = utcNow;

        public void SetUtcNow(DateTimeOffset value) => _utcNow = value;

        public override DateTimeOffset GetUtcNow() => _utcNow;
    }
}
