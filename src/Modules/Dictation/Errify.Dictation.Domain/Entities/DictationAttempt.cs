using Errify.SharedKernel.Domain;

namespace Errify.Dictation.Domain.Entities;

public sealed class DictationAttempt : Entity
{
    private DictationAttempt()
    {
    }

    private DictationAttempt(
        Guid id,
        Guid userId,
        Guid dictationItemId,
        string submittedText,
        int accuracyPercent,
        int matchedWords,
        int totalExpectedWords,
        DateTimeOffset createdAtUtc)
        : base(id)
    {
        UserId = userId;
        DictationItemId = dictationItemId;
        SubmittedText = submittedText;
        AccuracyPercent = accuracyPercent;
        MatchedWords = matchedWords;
        TotalExpectedWords = totalExpectedWords;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid UserId { get; private set; }

    public Guid DictationItemId { get; private set; }

    public string SubmittedText { get; private set; } = string.Empty;

    public int AccuracyPercent { get; private set; }

    public int MatchedWords { get; private set; }

    public int TotalExpectedWords { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static DictationAttempt Create(
        Guid userId,
        Guid dictationItemId,
        string submittedText,
        int accuracyPercent,
        int matchedWords,
        int totalExpectedWords,
        DateTimeOffset createdAtUtc)
    {
        return new DictationAttempt(
            Guid.NewGuid(),
            userId,
            dictationItemId,
            submittedText.Trim(),
            Math.Clamp(accuracyPercent, 0, 100),
            Math.Max(0, matchedWords),
            Math.Max(0, totalExpectedWords),
            createdAtUtc);
    }
}
