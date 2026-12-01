using Errify.Gamification.Domain.Enums;

namespace Errify.Gamification.Application.Models;

public sealed record UserCardItemDto(
    Guid CardId,
    string Code,
    string Title,
    string Description,
    CardCategory Category,
    CardRarity Rarity,
    string IconKey,
    bool IsOwned,
    int Quantity,
    DateTimeOffset? AwardedAtUtc,
    DateTimeOffset? LastAwardedAtUtc,
    long? RecipientNumber,
    long TotalIssuedCount,
    string UnlockHint,
    string? RelatedErrorPatternCode,
    string? KnowledgeSummary,
    string? ExampleIncorrect,
    string? ExampleCorrect,
    string? StudyTipVi);

public sealed record MyCardsCollectionDto(
    int OwnedCount,
    int TotalCount,
    IReadOnlyList<UserCardItemDto> Cards);

public sealed record CardDetailDto(
    Guid CardId,
    string Code,
    string Title,
    string Description,
    CardCategory Category,
    CardRarity Rarity,
    string IconKey,
    bool IsOwned,
    int Quantity,
    DateTimeOffset? AwardedAtUtc,
    DateTimeOffset? LastAwardedAtUtc,
    long? RecipientNumber,
    long TotalIssuedCount,
    string UnlockHint,
    string? RelatedErrorPatternCode,
    string? KnowledgeSummary,
    string? ExampleIncorrect,
    string? ExampleCorrect,
    string? StudyTipVi,
    bool CanPracticeRelatedContent);
