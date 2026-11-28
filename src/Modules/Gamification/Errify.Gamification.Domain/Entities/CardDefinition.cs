using Errify.Gamification.Domain.Enums;
using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.Gamification.Domain.Entities;

public sealed class CardDefinition : AggregateRoot
{
    private CardDefinition()
    {
    }

    private CardDefinition(
        Guid id,
        string code,
        string title,
        string description,
        CardCategory category,
        CardRarity rarity,
        string iconKey,
        CardUnlockRuleType unlockRuleType,
        int unlockThreshold,
        string unlockHint,
        DateTimeOffset createdAtUtc)
        : base(id)
    {
        Code = code;
        Title = title;
        Description = description;
        Category = category;
        Rarity = rarity;
        IconKey = iconKey;
        UnlockRuleType = unlockRuleType;
        UnlockThreshold = unlockThreshold;
        UnlockHint = unlockHint;
        IssuedCount = 0;
        CreatedAtUtc = createdAtUtc;
    }

    public string Code { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public CardCategory Category { get; private set; }

    public CardRarity Rarity { get; private set; }

    public string IconKey { get; private set; } = string.Empty;

    public CardUnlockRuleType UnlockRuleType { get; private set; }

    public int UnlockThreshold { get; private set; }

    public string UnlockHint { get; private set; } = string.Empty;

    public long IssuedCount { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static CardDefinition Create(
        Guid id,
        string code,
        string title,
        string description,
        CardCategory category,
        CardRarity rarity,
        string iconKey,
        CardUnlockRuleType unlockRuleType,
        int unlockThreshold,
        string unlockHint,
        DateTimeOffset createdAtUtc)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("Gamification.InvalidCardId", "Card definition Id cannot be empty.");
        }

        if (string.IsNullOrWhiteSpace(code))
        {
            throw new DomainException("Gamification.InvalidCardCode", "Card code is required.");
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainException("Gamification.InvalidCardTitle", "Card title is required.");
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            throw new DomainException("Gamification.InvalidCardDescription", "Card description is required.");
        }

        return new CardDefinition(
            id,
            code.Trim().ToUpperInvariant(),
            title.Trim(),
            description.Trim(),
            category,
            rarity,
            string.IsNullOrWhiteSpace(iconKey) ? "spark" : iconKey.Trim(),
            unlockRuleType,
            Math.Max(0, unlockThreshold),
            (unlockHint ?? string.Empty).Trim(),
            createdAtUtc);
    }

    public long IssueNextRecipientNumber()
    {
        IssuedCount++;
        return IssuedCount;
    }
}
