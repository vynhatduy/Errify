using Errify.Gamification.Application.Abstractions;
using Errify.Gamification.Domain.Entities;
using Errify.Gamification.Domain.Enums;

namespace Errify.Gamification.Application.Services;

public interface ICardAwardService
{
    Task<IReadOnlyList<UserCard>> EvaluateAndAwardAsync(
        Guid userId,
        GamificationProfile? profile,
        CancellationToken cancellationToken = default);
}

public static class DefaultCardCatalog
{
    private static readonly DateTimeOffset CatalogEpoch = new(2026, 11, 28, 0, 0, 0, TimeSpan.Zero);

    public static IReadOnlyList<CardDefinition> CreateDefaultDefinitions()
    {
        return
        [
            // 1. Thẻ Từ vựng (Vocabulary)
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000001"),
                "VOCAB_FIRST_STEP",
                "Khởi Đầu Từ Vựng",
                "Dành cho học viên bắt đầu hành trình mở rộng vốn từ tiếng Anh trên Errify.",
                CardCategory.Vocabulary,
                CardRarity.Common,
                "book",
                CardUnlockRuleType.MemberJoined,
                0,
                "Tự động mở khóa khi gia nhập Errify",
                CatalogEpoch),
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000002"),
                "VOCAB_HUNTER_100",
                "Thợ Săn Từ Mới",
                "Ghi nhận sự kiên trì tích lũy từ vựng và vượt mốc 100 điểm kinh nghiệm.",
                CardCategory.Vocabulary,
                CardRarity.Rare,
                "book",
                CardUnlockRuleType.TotalXp,
                100,
                "Đạt 100 XP từ các phiên luyện tập",
                CatalogEpoch),
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000003"),
                "VOCAB_LIVING_DICTIONARY",
                "Từ Điển Sống",
                "Trao cho người học sở hữu nền tảng từ vựng vững chắc với 500 XP trở lên.",
                CardCategory.Vocabulary,
                CardRarity.Epic,
                "book",
                CardUnlockRuleType.TotalXp,
                500,
                "Đạt 500 XP từ các phiên luyện tập",
                CatalogEpoch),

            // 2. Thẻ Ngữ pháp (Grammar)
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000004"),
                "GRAMMAR_FOUNDATION",
                "Nền Tảng Ngữ Pháp",
                "Chứng nhận hoàn thành phiên luyện tập đầu tiên và bắt đầu sửa lỗi ngữ pháp hệ thống.",
                CardCategory.Grammar,
                CardRarity.Common,
                "layers",
                CardUnlockRuleType.FirstSession,
                1,
                "Hoàn thành phiên luyện tập đầu tiên",
                CatalogEpoch),
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000005"),
                "GRAMMAR_GUARDIAN",
                "Người Gác Đền Ngữ Pháp",
                "Ghi nhận khả năng làm chủ cấu trúc câu, thì và mệnh đề sau khi đạt 200 XP.",
                CardCategory.Grammar,
                CardRarity.Rare,
                "layers",
                CardUnlockRuleType.TotalXp,
                200,
                "Đạt 200 XP từ các phiên luyện tập",
                CatalogEpoch),
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000006"),
                "GRAMMAR_ARCHITECT",
                "Kiến Trúc Sư Câu Chữ",
                "Danh hiệu cao cấp dành cho học viên đạt 800 XP với độ chính xác ngữ pháp ổn định.",
                CardCategory.Grammar,
                CardRarity.Legendary,
                "layers",
                CardUnlockRuleType.TotalXp,
                800,
                "Đạt 800 XP từ các phiên luyện tập",
                CatalogEpoch),

            // 3. Thẻ Phát âm & Chính tả (Pronunciation)
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000007"),
                "PRONUN_SHARP_EAR",
                "Tai Nghe Tinh Tường",
                "Khích lệ học viên luyện nghe và nhận diện chính tả chuẩn xác từ những bài đầu.",
                CardCategory.Pronunciation,
                CardRarity.Common,
                "mic",
                CardUnlockRuleType.TotalXp,
                50,
                "Đạt 50 XP từ các phiên luyện tập",
                CatalogEpoch),
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000008"),
                "PRONUN_PRECISION",
                "Chuẩn Mực Chính Tả",
                "Trao cho người học duy trì sự tỉ mỉ trong phát âm và chính tả đạt mốc 300 XP.",
                CardCategory.Pronunciation,
                CardRarity.Epic,
                "mic",
                CardUnlockRuleType.TotalXp,
                300,
                "Đạt 300 XP từ các phiên luyện tập",
                CatalogEpoch),

            // 4. Thẻ Chuỗi ngày (Streak)
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000009"),
                "STREAK_SPARK_1",
                "Ngọn Lửa Đầu Tiên",
                "Thắp sáng chuỗi ngày học đầu tiên của bạn trên hành trình cải thiện tiếng Anh.",
                CardCategory.Streak,
                CardRarity.Common,
                "flame",
                CardUnlockRuleType.HighestStreak,
                1,
                "Đạt chuỗi học 1 ngày liên tiếp",
                CatalogEpoch),
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000010"),
                "STREAK_STEADY_3",
                "Bền Bỉ 3 Ngày",
                "Duy trì thói quen luyện tập 3 ngày liên tục không gián đoạn.",
                CardCategory.Streak,
                CardRarity.Rare,
                "flame",
                CardUnlockRuleType.HighestStreak,
                3,
                "Đạt chuỗi học 3 ngày liên tiếp",
                CatalogEpoch),
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000011"),
                "STREAK_DISCIPLINE_7",
                "Kỷ Luật 7 Ngày",
                "Một tuần trọn vẹn giữ vững nhịp độ học tập và ôn lỗi sai mỗi ngày.",
                CardCategory.Streak,
                CardRarity.Epic,
                "flame",
                CardUnlockRuleType.HighestStreak,
                7,
                "Đạt chuỗi học 7 ngày liên tiếp",
                CatalogEpoch),
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000012"),
                "STREAK_LEGEND_30",
                "Huyền Thoại 30 Ngày",
                "Biểu tượng của sự kiên định phi thường với chuỗi 30 ngày học liên tiếp.",
                CardCategory.Streak,
                CardRarity.Legendary,
                "flame",
                CardUnlockRuleType.HighestStreak,
                30,
                "Đạt chuỗi học 30 ngày liên tiếp",
                CatalogEpoch),

            // 5. Thẻ Cột mốc (Milestone)
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000013"),
                "MILESTONE_PIONEER",
                "Thành Viên Errify",
                "Thẻ định danh chính thức ghi dấu thứ tự gia nhập cộng đồng học tiếng Anh từ lỗi sai.",
                CardCategory.Milestone,
                CardRarity.Rare,
                "award",
                CardUnlockRuleType.MemberJoined,
                0,
                "Tự động mở khóa khi gia nhập Errify",
                CatalogEpoch),
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000014"),
                "MILESTONE_XP_1000",
                "Chinh Phục 1.000 XP",
                "Cột mốc đáng tự hào dành cho những học viên vượt ngưỡng 1.000 điểm kinh nghiệm.",
                CardCategory.Milestone,
                CardRarity.Legendary,
                "award",
                CardUnlockRuleType.TotalXp,
                1000,
                "Đạt tổng 1.000 XP",
                CatalogEpoch),

            // 6. Thẻ Cộng đồng (Community)
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000015"),
                "COMMUNITY_COMPANION",
                "Người Đồng Hành",
                "Ghi nhận tinh thần học tập tích cực và đồng hành cùng cộng đồng học viên Errify.",
                CardCategory.Community,
                CardRarity.Rare,
                "users",
                CardUnlockRuleType.TotalXp,
                150,
                "Đạt 150 XP và đồng hành cùng cộng đồng",
                CatalogEpoch)
        ];
    }
}

public sealed class CardAwardService : ICardAwardService
{
    private readonly ICardRepository _cardRepository;
    private readonly IGamificationUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public CardAwardService(
        ICardRepository cardRepository,
        IGamificationUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _cardRepository = cardRepository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<UserCard>> EvaluateAndAwardAsync(
        Guid userId,
        GamificationProfile? profile,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            return [];
        }

        IReadOnlyList<CardDefinition> definitions = await _cardRepository
            .GetAllDefinitionsAsync(cancellationToken)
            .ConfigureAwait(false);

        bool hasChanges = false;
        if (definitions.Count == 0)
        {
            IReadOnlyList<CardDefinition> defaults = DefaultCardCatalog.CreateDefaultDefinitions();
            await _cardRepository.AddDefinitionsAsync(defaults, cancellationToken).ConfigureAwait(false);
            definitions = defaults;
            hasChanges = true;
        }

        IReadOnlyList<UserCard> existingCards = await _cardRepository
            .GetUserCardsAsync(userId, cancellationToken)
            .ConfigureAwait(false);

        HashSet<Guid> ownedCardIds = existingCards.Select(static c => c.CardDefinitionId).ToHashSet();
        List<UserCard> newlyAwarded = [];
        DateTimeOffset now = _timeProvider.GetUtcNow();

        foreach (CardDefinition definition in definitions)
        {
            if (ownedCardIds.Contains(definition.Id))
            {
                continue;
            }

            if (!IsEligible(definition, profile))
            {
                continue;
            }

            long recipientNumber = definition.IssueNextRecipientNumber();
            UserCard awarded = UserCard.Create(
                Guid.NewGuid(),
                userId,
                definition.Id,
                recipientNumber,
                now);

            await _cardRepository.AddUserCardAsync(awarded, cancellationToken).ConfigureAwait(false);
            ownedCardIds.Add(definition.Id);
            newlyAwarded.Add(awarded);
            hasChanges = true;
        }

        if (hasChanges)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return newlyAwarded;
    }

    private static bool IsEligible(CardDefinition definition, GamificationProfile? profile)
    {
        return definition.UnlockRuleType switch
        {
            CardUnlockRuleType.MemberJoined => true,
            CardUnlockRuleType.FirstSession => profile is not null && (profile.TotalXp > 0 || profile.HighestStreak >= 1 || profile.LastActiveDateUtc.HasValue),
            CardUnlockRuleType.TotalXp => profile is not null && profile.TotalXp >= definition.UnlockThreshold,
            CardUnlockRuleType.HighestStreak => profile is not null && profile.HighestStreak >= definition.UnlockThreshold,
            _ => false
        };
    }
}
