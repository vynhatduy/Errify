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

    public DateTimeOffset? NextReviewAtUtc { get; private set; }

    public int ReviewIntervalDays { get; private set; }

    public int ReviewCount { get; private set; }

    public DateTimeOffset? LastReviewedAtUtc { get; private set; }

    public bool? LastRemembered { get; private set; }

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

    public void RecordReview(bool remembered, DateTimeOffset now)
    {
        if (remembered)
        {
            ReviewIntervalDays = ReviewIntervalDays switch
            {
                < 1 => 1,
                1 => 3,
                < 7 => 7,
                _ => Math.Min(30, ReviewIntervalDays * 2)
            };
            LastRemembered = true;
        }
        else
        {
            ReviewIntervalDays = 1;
            LastRemembered = false;
        }

        ReviewCount++;
        LastReviewedAtUtc = now;
        NextReviewAtUtc = now.AddDays(ReviewIntervalDays);
    }

    public bool IsDueForReview(DateTimeOffset now) =>
        NextReviewAtUtc is null || NextReviewAtUtc.Value <= now;
}
