using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.AIIntegration.Domain.Entities;

public sealed class UserStudyCard : AggregateRoot
{
    private static readonly int[] SrsIntervalsDays = [1, 3, 7, 14, 30];

    private UserStudyCard()
    {
    }

    private UserStudyCard(
        Guid id,
        Guid userId,
        string title,
        string frontContent,
        string backExplanation,
        string? exampleSentence,
        string? errorPatternCode,
        Guid? sourceConversationId,
        DateTimeOffset now)
        : base(id)
    {
        UserId = userId;
        Title = title;
        FrontContent = frontContent;
        BackExplanation = backExplanation;
        ExampleSentence = exampleSentence;
        ErrorPatternCode = errorPatternCode;
        SourceConversationId = sourceConversationId;
        IntervalDays = 1;
        RepetitionCount = 0;
        NextReviewAtUtc = now.AddDays(1);
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
    }

    public Guid UserId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string FrontContent { get; private set; } = string.Empty;

    public string BackExplanation { get; private set; } = string.Empty;

    public string? ExampleSentence { get; private set; }

    public string? ErrorPatternCode { get; private set; }

    public Guid? SourceConversationId { get; private set; }

    public int IntervalDays { get; private set; }

    public int RepetitionCount { get; private set; }

    public DateTimeOffset NextReviewAtUtc { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static UserStudyCard Create(
        Guid id,
        Guid userId,
        string title,
        string frontContent,
        string backExplanation,
        string? exampleSentence,
        string? errorPatternCode,
        Guid? sourceConversationId,
        DateTimeOffset now)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("StudyCard.InvalidId", "Card Id cannot be empty.");
        }

        if (userId == Guid.Empty)
        {
            throw new DomainException("StudyCard.InvalidUserId", "User Id cannot be empty.");
        }

        string safeTitle = string.IsNullOrWhiteSpace(title) ? "Ghi chú ngữ pháp" : title.Trim();
        if (safeTitle.Length > 200)
        {
            safeTitle = safeTitle[..200];
        }

        string safeFront = (frontContent ?? string.Empty).Trim();
        string safeBack = (backExplanation ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(safeFront) || string.IsNullOrEmpty(safeBack))
        {
            throw new DomainException("StudyCard.EmptyContent", "Front content and explanation are required.");
        }

        if (safeFront.Length > 1000)
        {
            safeFront = safeFront[..1000];
        }

        if (safeBack.Length > 4000)
        {
            safeBack = safeBack[..4000];
        }

        string? safeExample = string.IsNullOrWhiteSpace(exampleSentence) ? null : exampleSentence.Trim();
        if (safeExample is { Length: > 1000 })
        {
            safeExample = safeExample[..1000];
        }

        string? safePattern = string.IsNullOrWhiteSpace(errorPatternCode) ? null : errorPatternCode.Trim().ToUpperInvariant();
        if (safePattern is { Length: > 128 })
        {
            safePattern = safePattern[..128];
        }

        return new UserStudyCard(
            id,
            userId,
            safeTitle,
            safeFront,
            safeBack,
            safeExample,
            safePattern,
            sourceConversationId,
            now);
    }

    public void RecordReview(bool remembered, DateTimeOffset now)
    {
        if (remembered)
        {
            RepetitionCount++;
            int idx = Math.Min(RepetitionCount, SrsIntervalsDays.Length - 1);
            IntervalDays = SrsIntervalsDays[idx];
        }
        else
        {
            RepetitionCount = 0;
            IntervalDays = 1;
        }

        NextReviewAtUtc = now.AddDays(IntervalDays);
        UpdatedAtUtc = now;
    }
}
