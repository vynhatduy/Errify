using Errify.Gamification.Application.Services;
using Errify.Gamification.Contracts;

namespace Errify.Gamification.Infrastructure.Contracts;

public sealed class GamificationCardAwardGateway : ICardAwardGateway
{
    private readonly ICardAwardService _cardAwardService;

    public GamificationCardAwardGateway(ICardAwardService cardAwardService)
    {
        _cardAwardService = cardAwardService;
    }

    public Task<IReadOnlyList<AwardedCardContract>> AwardForCorrectAnswerAsync(
        Guid userId,
        IReadOnlyList<string> errorPatternCodes,
        CancellationToken cancellationToken = default)
    {
        return _cardAwardService.AwardForErrorPatternsAsync(userId, errorPatternCodes, cancellationToken);
    }
}
