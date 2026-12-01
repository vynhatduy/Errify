using Errify.Gamification.Application.Abstractions;
using Errify.Gamification.Application.Services;
using Errify.Gamification.Contracts;
using Errify.Gamification.Domain.Entities;
using Errify.Gamification.Domain.Enums;
using FluentAssertions;

namespace Errify.Tests.Unit.Gamification;

[Trait("Category", "Unit")]
public sealed class KnowledgeCardAwardTests
{
    [Fact]
    public async Task AwardForErrorPatternsAsync_FirstTime_ReturnsIsFirstTimeTrueAndQuantityOne()
    {
        var repo = new InMemoryCardRepository();
        var uow = new FakeGamificationUnitOfWork();
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        var service = new CardAwardService(repo, uow, clock);
        Guid userId = Guid.NewGuid();

        IReadOnlyList<AwardedCardContract> awarded = await service.AwardForErrorPatternsAsync(
            userId,
            ["PERFECT_VS_PAST_SIMPLE"]);

        awarded.Should().HaveCount(1);
        awarded[0].Code.Should().Be("KNOW_GRAMMAR_PERFECT_PAST");
        awarded[0].Category.Should().Be((int)CardCategory.Grammar);
        awarded[0].IsFirstTime.Should().BeTrue();
        awarded[0].NewQuantity.Should().Be(1);
        awarded[0].RecipientNumber.Should().Be(1);
    }

    [Fact]
    public async Task AwardForErrorPatternsAsync_SecondAndThirdTime_ReturnsIsFirstTimeFalseAndIncrementsQuantity()
    {
        var repo = new InMemoryCardRepository();
        var uow = new FakeGamificationUnitOfWork();
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        var service = new CardAwardService(repo, uow, clock);
        Guid userId = Guid.NewGuid();

        IReadOnlyList<AwardedCardContract> first = await service.AwardForErrorPatternsAsync(
            userId,
            ["COLLOCATION_ERROR"]);

        clock.Advance(TimeSpan.FromMinutes(5));
        IReadOnlyList<AwardedCardContract> second = await service.AwardForErrorPatternsAsync(
            userId,
            ["COLLOCATION_ERROR"]);

        clock.Advance(TimeSpan.FromMinutes(10));
        IReadOnlyList<AwardedCardContract> third = await service.AwardForErrorPatternsAsync(
            userId,
            ["COLLOCATION_ERROR"]);

        first.Should().ContainSingle(c => c.IsFirstTime && c.NewQuantity == 1 && c.RecipientNumber == 1);
        second.Should().ContainSingle(c => !c.IsFirstTime && c.NewQuantity == 2 && c.RecipientNumber == 1);
        third.Should().ContainSingle(c => !c.IsFirstTime && c.NewQuantity == 3 && c.RecipientNumber == 1);

        UserCard stored = repo.UserCards.Single(c => c.UserId == userId);
        stored.Quantity.Should().Be(3);
        stored.LastAwardedAtUtc.Should().Be(new DateTimeOffset(2026, 12, 1, 10, 15, 0, TimeSpan.Zero));
        stored.AwardedAtUtc.Should().Be(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task EnsureCatalogSyncedAsync_AppendsMissingKnowledgeCardsWithoutDuplicatingExisting()
    {
        var repo = new InMemoryCardRepository();
        var legacyCards = DefaultCardCatalog.CreateDefaultDefinitions()
            .Where(static c => c.UnlockRuleType != CardUnlockRuleType.ErrorPatternMastery)
            .ToList();
        await repo.AddDefinitionsAsync(legacyCards);

        var uow = new FakeGamificationUnitOfWork();
        var service = new CardAwardService(repo, uow, TimeProvider.System);

        IReadOnlyList<CardDefinition> synced = await service.EnsureCatalogSyncedAsync();

        synced.Should().HaveCount(DefaultCardCatalog.CreateDefaultDefinitions().Count);
        synced.Count(static c => c.UnlockRuleType == CardUnlockRuleType.ErrorPatternMastery).Should().Be(16);
    }

    private sealed class InMemoryCardRepository : ICardRepository
    {
        public List<CardDefinition> Definitions { get; } = [];
        public List<UserCard> UserCards { get; } = [];

        public Task<IReadOnlyList<CardDefinition>> GetAllDefinitionsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<CardDefinition>>(Definitions.ToList());

        public Task<IReadOnlyList<UserCard>> GetUserCardsAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<UserCard>>(UserCards.Where(c => c.UserId == userId).ToList());

        public Task AddDefinitionsAsync(IEnumerable<CardDefinition> definitions, CancellationToken cancellationToken = default)
        {
            Definitions.AddRange(definitions);
            return Task.CompletedTask;
        }

        public Task AddUserCardAsync(UserCard userCard, CancellationToken cancellationToken = default)
        {
            UserCards.Add(userCard);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeGamificationUnitOfWork : IGamificationUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    }

    private sealed class MutableTimeProvider : TimeProvider
    {
        private DateTimeOffset _utcNow;

        public MutableTimeProvider(DateTimeOffset initialUtcNow) => _utcNow = initialUtcNow;

        public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);

        public override DateTimeOffset GetUtcNow() => _utcNow;
    }
}
