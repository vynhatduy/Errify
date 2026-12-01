namespace Errify.Gamification.Domain.Enums;

public enum CardCategory
{
    Vocabulary = 1,
    Grammar = 2,
    Pronunciation = 3,
    Streak = 4,
    Milestone = 5,
    Community = 6
}

public enum CardRarity
{
    Common = 1,
    Rare = 2,
    Epic = 3,
    Legendary = 4
}

public enum CardUnlockRuleType
{
    MemberJoined = 1,
    TotalXp = 2,
    HighestStreak = 3,
    FirstSession = 4,
    ErrorPatternMastery = 5
}
