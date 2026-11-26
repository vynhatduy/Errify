using Errify.AdaptiveLearning.Domain.Enums;
using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.AdaptiveLearning.Domain.Entities;

public sealed record DailyReviewItemSpec(string ErrorPatternCode, Guid QuestionId);

public sealed class DailyReviewQueue : AggregateRoot
{
    private readonly List<ReviewItem> _items = [];

    private DailyReviewQueue()
    {
    }

    private DailyReviewQueue(
        Guid id,
        Guid userId,
        DateOnly date,
        DateTimeOffset createdAtUtc)
        : base(id)
    {
        UserId = userId;
        Date = date;
        Status = DailyReviewQueueStatus.Pending;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid UserId { get; private set; }

    public DateOnly Date { get; private set; }

    public DailyReviewQueueStatus Status { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public IReadOnlyCollection<ReviewItem> Items => _items.AsReadOnly();

    public static DailyReviewQueue Create(
        Guid id,
        Guid userId,
        DateOnly date,
        IEnumerable<DailyReviewItemSpec> items,
        DateTimeOffset now)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("AdaptiveLearning.InvalidQueueId", "Queue Id cannot be empty.");
        }

        if (userId == Guid.Empty)
        {
            throw new DomainException("AdaptiveLearning.InvalidUserId", "User Id cannot be empty.");
        }

        ArgumentNullException.ThrowIfNull(items);
        List<DailyReviewItemSpec> specs = items.ToList();

        if (specs.Count == 0)
        {
            throw new DomainException("AdaptiveLearning.EmptyQueue", "DailyReviewQueue must contain at least one item.");
        }

        var seenQuestionIds = new HashSet<Guid>();
        var queue = new DailyReviewQueue(id, userId, date, now);

        for (int index = 0; index < specs.Count; index++)
        {
            DailyReviewItemSpec spec = specs[index];
            if (string.IsNullOrWhiteSpace(spec.ErrorPatternCode))
            {
                throw new DomainException("AdaptiveLearning.InvalidPatternCode", "ErrorPatternCode cannot be empty.");
            }

            if (spec.QuestionId == Guid.Empty)
            {
                throw new DomainException("AdaptiveLearning.InvalidQuestionId", "Question Id cannot be empty.");
            }

            if (!seenQuestionIds.Add(spec.QuestionId))
            {
                throw new DomainException(
                    "AdaptiveLearning.DuplicateQuestion",
                    $"Question '{spec.QuestionId}' cannot appear more than once in a DailyReviewQueue.");
            }

            queue._items.Add(new ReviewItem(
                Guid.NewGuid(),
                id,
                spec.ErrorPatternCode.Trim(),
                spec.QuestionId,
                index));
        }

        return queue;
    }

    public void MarkCompleted()
    {
        Status = DailyReviewQueueStatus.Completed;
    }
}
