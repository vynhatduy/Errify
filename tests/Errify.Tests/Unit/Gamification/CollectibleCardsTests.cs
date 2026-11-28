using Errify.Gamification.Application.Abstractions;
using Errify.Gamification.Application.Models;
using Errify.Gamification.Application.Queries.GetMyCards;
using Errify.Gamification.Application.Services;
using Errify.Gamification.Domain.Entities;
using Errify.Gamification.Domain.Enums;
using Errify.SharedKernel.Results;
using FluentAssertions;
using NSubstitute;

namespace Errify.Tests.Unit.Gamification;

[Trait("Category", "Unit")]
public sealed class CollectibleCardsTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    [Fact]
    public async Task CardAwardService_ShouldAssignSequentialSystemRecipientNumbers_AndRemainIdempotent()
    {
        var definitions = DefaultCardCatalog.CreateDefaultDefinitions().ToList();
        var userCards = new List<UserCard>();

        ICardRepository cardRepository = Substitute.For<ICardRepository>();
        cardRepository.GetAllDefinitionsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<IReadOnlyList<CardDefinition>>(definitions));
        cardRepository.GetUserCardsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ci => Task.FromResult<IReadOnlyList<UserCard>>(
                userCards.Where(c => c.UserId == ci.Arg<Guid>()).ToList()));
        cardRepository.AddUserCardAsync(Arg.Any<UserCard>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                userCards.Add(ci.Arg<UserCard>());
                return Task.CompletedTask;
            });

        IGamificationUnitOfWork unitOfWork = Substitute.For<IGamificationUnitOfWork>();
        var timeProvider = new FixedTimeProvider(FixedNow);
        var service = new CardAwardService(cardRepository, unitOfWork, timeProvider);

        Guid user1 = Guid.NewGuid();
        Guid user2 = Guid.NewGuid();

        IReadOnlyList<UserCard> firstAward = await service.EvaluateAndAwardAsync(user1, null);
        firstAward.Should().NotBeEmpty();
        firstAward.Should().OnlyContain(c => c.RecipientNumber == 1);

        // Calling again for user1 must not duplicate or increment recipient number
        IReadOnlyList<UserCard> duplicateCheck = await service.EvaluateAndAwardAsync(user1, null);
        duplicateCheck.Should().BeEmpty();

        // Second user receives RecipientNumber = 2 for the same cards
        IReadOnlyList<UserCard> secondAward = await service.EvaluateAndAwardAsync(user2, null);
        secondAward.Should().HaveCount(firstAward.Count);
        secondAward.Should().OnlyContain(c => c.RecipientNumber == 2);
    }

    [Fact]
    public async Task GetMyCardsQuery_ShouldReturnCategorizedCardsWithRecipientNumberAndAwardDate()
    {
        var definitions = DefaultCardCatalog.CreateDefaultDefinitions().ToList();
        var userCards = new List<UserCard>();
        Guid userId = Guid.NewGuid();

        GamificationProfile profile = GamificationProfile.Create(Guid.NewGuid(), userId, FixedNow);
        profile.AwardXp(250, FixedNow);
        profile.UpdateStreak(FixedNow);

        IGamificationProfileRepository profileRepository = Substitute.For<IGamificationProfileRepository>();
        profileRepository.FindByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns(profile);

        ICardRepository cardRepository = Substitute.For<ICardRepository>();
        cardRepository.GetAllDefinitionsAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<IReadOnlyList<CardDefinition>>(definitions));
        cardRepository.GetUserCardsAsync(userId, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<IReadOnlyList<UserCard>>(userCards.Where(c => c.UserId == userId).ToList()));
        cardRepository.AddUserCardAsync(Arg.Any<UserCard>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                userCards.Add(ci.Arg<UserCard>());
                return Task.CompletedTask;
            });

        IGamificationUnitOfWork unitOfWork = Substitute.For<IGamificationUnitOfWork>();
        var timeProvider = new FixedTimeProvider(FixedNow);
        var awardService = new CardAwardService(cardRepository, unitOfWork, timeProvider);
        var handler = new GetMyCardsQueryHandler(profileRepository, cardRepository, awardService);

        Result<MyCardsCollectionDto> result = await handler.HandleAsync(new GetMyCardsQuery(userId));

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(definitions.Count);
        result.Value.OwnedCount.Should().BeGreaterThan(0);

        result.Value.Cards.Should().Contain(c => c.Category == CardCategory.Vocabulary && c.IsOwned && c.RecipientNumber == 1 && c.AwardedAtUtc == FixedNow);
        result.Value.Cards.Should().Contain(c => c.Category == CardCategory.Grammar && c.IsOwned && !string.IsNullOrWhiteSpace(c.Description));
        result.Value.Cards.Should().Contain(c => !c.IsOwned && c.RecipientNumber == null);
    }
}
