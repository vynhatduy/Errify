namespace Errify.Gamification.Contracts;

public sealed record AwardedCardContract(
    Guid CardId,
    string Code,
    string Title,
    string Description,
    int Category,
    int Rarity,
    string IconKey,
    bool IsFirstTime,
    int NewQuantity,
    long RecipientNumber);

public interface ICardAwardGateway
{
    Task<IReadOnlyList<AwardedCardContract>> AwardForCorrectAnswerAsync(
        Guid userId,
        IReadOnlyList<string> errorPatternCodes,
        CancellationToken cancellationToken = default);
}
