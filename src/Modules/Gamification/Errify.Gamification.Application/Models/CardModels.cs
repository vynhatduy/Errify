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
    DateTimeOffset? AwardedAtUtc,
    long? RecipientNumber,
    long TotalIssuedCount,
    string UnlockHint);

public sealed record MyCardsCollectionDto(
    int OwnedCount,
    int TotalCount,
    IReadOnlyList<UserCardItemDto> Cards);
