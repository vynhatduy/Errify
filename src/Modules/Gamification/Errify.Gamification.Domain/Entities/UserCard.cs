using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.Gamification.Domain.Entities;

public sealed class UserCard : Entity
{
    private UserCard()
    {
    }

    private UserCard(
        Guid id,
        Guid userId,
        Guid cardDefinitionId,
        long recipientNumber,
        DateTimeOffset awardedAtUtc)
        : base(id)
    {
        UserId = userId;
        CardDefinitionId = cardDefinitionId;
        RecipientNumber = recipientNumber;
        Quantity = 1;
        AwardedAtUtc = awardedAtUtc;
        LastAwardedAtUtc = awardedAtUtc;
    }

    public Guid UserId { get; private set; }

    public Guid CardDefinitionId { get; private set; }

    public long RecipientNumber { get; private set; }

    public int Quantity { get; private set; } = 1;

    public DateTimeOffset AwardedAtUtc { get; private set; }

    public DateTimeOffset LastAwardedAtUtc { get; private set; }

    public static UserCard Create(
        Guid id,
        Guid userId,
        Guid cardDefinitionId,
        long recipientNumber,
        DateTimeOffset awardedAtUtc)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("Gamification.InvalidUserCardId", "UserCard Id cannot be empty.");
        }

        if (userId == Guid.Empty)
        {
            throw new DomainException("Gamification.InvalidUserId", "User Id cannot be empty.");
        }

        if (cardDefinitionId == Guid.Empty)
        {
            throw new DomainException("Gamification.InvalidCardId", "Card definition Id cannot be empty.");
        }

        if (recipientNumber <= 0)
        {
            throw new DomainException("Gamification.InvalidRecipientNumber", "Recipient number must be positive.");
        }

        return new UserCard(id, userId, cardDefinitionId, recipientNumber, awardedAtUtc);
    }

    public void IncrementQuantity(DateTimeOffset awardedAtUtc)
    {
        Quantity = Math.Max(1, Quantity) + 1;
        LastAwardedAtUtc = awardedAtUtc;
    }
}
