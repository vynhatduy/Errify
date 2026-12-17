using Errify.SharedKernel.Domain;

namespace Errify.AdaptiveLearning.Domain.Entities;

public sealed class ReviewItem : Entity
{
    private ReviewItem()
    {
    }

    internal ReviewItem(
        Guid id,
        Guid queueId,
        string errorPatternCode,
        Guid questionId,
        int orderIndex)
        : base(id)
    {
        QueueId = queueId;
        ErrorPatternCode = errorPatternCode;
        QuestionId = questionId;
        OrderIndex = orderIndex;
    }

    public Guid QueueId { get; private set; }

    public string ErrorPatternCode { get; private set; } = string.Empty;

    public Guid QuestionId { get; private set; }

    public int OrderIndex { get; private set; }

    public Guid? SubmittedOptionId { get; private set; }

    public bool? IsCorrect { get; private set; }

    public DateTimeOffset? AnsweredAtUtc { get; private set; }

    public bool IsAnswered => AnsweredAtUtc.HasValue;

    internal void RecordAnswer(Guid submittedOptionId, bool isCorrect, DateTimeOffset answeredAtUtc)
    {
        SubmittedOptionId = submittedOptionId;
        IsCorrect = isCorrect;
        AnsweredAtUtc = answeredAtUtc;
    }
}
