using Errify.Learning.Domain.Enums;
using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.Learning.Domain.Entities;

public sealed record ReflexAttemptOutcome(
    bool IsFirstAttempt,
    bool ShouldRecordFailure,
    bool IsUnlockedNext,
    bool IsSessionCompleted);

public sealed class ReflexSession : AggregateRoot
{
    private readonly List<ReflexSessionItem> _items = [];

    private ReflexSession()
    {
    }

    private ReflexSession(
        Guid id,
        Guid userId,
        DateTimeOffset startedAtUtc)
        : base(id)
    {
        UserId = userId;
        Status = LearningSessionStatus.Active;
        StartedAtUtc = startedAtUtc;
    }

    public Guid UserId { get; private set; }

    public LearningSessionStatus Status { get; private set; }

    public DateTimeOffset StartedAtUtc { get; private set; }

    public DateTimeOffset? CompletedAtUtc { get; private set; }

    public IReadOnlyCollection<ReflexSessionItem> Items => _items.AsReadOnly();

    public static ReflexSession Start(
        Guid id,
        Guid userId,
        IEnumerable<(Guid QuestionId, string SignalTag, int ClusterIndex, int OrderIndex)> items,
        DateTimeOffset now)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("Learning.InvalidSessionId", "Session Id cannot be empty.");
        }

        if (userId == Guid.Empty)
        {
            throw new DomainException("Learning.InvalidUserId", "User Id cannot be empty.");
        }

        ArgumentNullException.ThrowIfNull(items);
        var itemList = items.ToList();
        if (itemList.Count == 0)
        {
            throw new DomainException("Learning.EmptyQuestionList", "A reflex session requires at least one question.");
        }

        var seen = new HashSet<Guid>();
        var session = new ReflexSession(id, userId, now);
        foreach ((Guid questionId, string signalTag, int clusterIndex, int orderIndex) in itemList)
        {
            if (questionId == Guid.Empty)
            {
                throw new DomainException("Learning.InvalidQuestionId", "Question Id cannot be empty.");
            }

            if (!seen.Add(questionId))
            {
                throw new DomainException(
                    "Learning.DuplicateQuestionInSession",
                    $"Question '{questionId}' appears more than once in the reflex session.");
            }

            session._items.Add(new ReflexSessionItem(
                Guid.NewGuid(),
                id,
                questionId,
                signalTag,
                clusterIndex,
                orderIndex));
        }

        return session;
    }

    public ReflexAttemptOutcome RecordAttempt(Guid questionId, bool isCorrect, DateTimeOffset now)
    {
        if (Status == LearningSessionStatus.Completed)
        {
            throw new DomainException(
                "Learning.SessionAlreadyCompleted",
                "Cannot submit attempts to a completed reflex session.");
        }

        ReflexSessionItem? item = _items.FirstOrDefault(i => i.QuestionId == questionId);
        if (item is null)
        {
            throw new DomainException(
                "Learning.QuestionNotInSession",
                $"Question '{questionId}' does not belong to reflex session '{Id}'.");
        }

        if (item.IsPassed)
        {
            return new ReflexAttemptOutcome(
                IsFirstAttempt: false,
                ShouldRecordFailure: false,
                IsUnlockedNext: true,
                IsSessionCompleted: Status == LearningSessionStatus.Completed);
        }

        bool isFirstAttempt = item.AttemptCount == 0;
        bool shouldRecordFailure = isFirstAttempt && !isCorrect;
        item.RecordAttempt(isCorrect, shouldRecordFailure, now);

        if (_items.All(static i => i.IsPassed))
        {
            Status = LearningSessionStatus.Completed;
            CompletedAtUtc = now;
        }

        return new ReflexAttemptOutcome(
            IsFirstAttempt: isFirstAttempt,
            ShouldRecordFailure: shouldRecordFailure,
            IsUnlockedNext: item.IsPassed,
            IsSessionCompleted: Status == LearningSessionStatus.Completed);
    }
}
