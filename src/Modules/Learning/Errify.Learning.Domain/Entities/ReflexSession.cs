using Errify.Learning.Domain.Enums;
using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.Learning.Domain.Entities;

public sealed record ReflexAttemptOutcome(
    bool IsFirstAttempt,
    bool ShouldRecordFailure,
    bool IsUnlockedNext,
    bool IsSessionCompleted,
    ReflexSessionItem? AppendedReviewItem = null);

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
        ArgumentNullException.ThrowIfNull(items);
        return Start(
            id,
            userId,
            items.Select(static i => (i.QuestionId, i.SignalTag, i.ClusterIndex, i.OrderIndex, "BlockedPast", string.Empty, (string?)null)),
            now);
    }

    public static ReflexSession Start(
        Guid id,
        Guid userId,
        IEnumerable<(Guid QuestionId, string SignalTag, int ClusterIndex, int OrderIndex, string Phase, string BaseVerb, string? PromptSentence)> items,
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
        foreach ((Guid questionId, string signalTag, int clusterIndex, int orderIndex, string phase, string baseVerb, string? promptSentence) in itemList)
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
                orderIndex,
                phase,
                baseVerb,
                isReviewItem: false,
                promptSentence));
        }

        return session;
    }

    public ReflexAttemptOutcome RecordAttempt(
        Guid questionId,
        bool isCorrect,
        DateTimeOffset now,
        int? responseTimeMs = null,
        string? promptSentence = null,
        string? correctAnswer = null,
        string? ruleVi = null)
    {
        if (Status == LearningSessionStatus.Completed)
        {
            throw new DomainException(
                "Learning.SessionAlreadyCompleted",
                "Cannot submit attempts to a completed reflex session.");
        }

        ReflexSessionItem? item = _items
            .Where(i => i.QuestionId == questionId && !i.IsPassed)
            .OrderBy(static i => i.OrderIndex)
            .FirstOrDefault()
            ?? _items.FirstOrDefault(i => i.QuestionId == questionId);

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
        bool shouldRecordFailure = !item.IsReviewItem && isFirstAttempt && !isCorrect;
        item.RecordAttempt(isCorrect, shouldRecordFailure, now, responseTimeMs, promptSentence, correctAnswer, ruleVi);

        ReflexSessionItem? appendedReview = null;
        if (shouldRecordFailure && !_items.Any(i => i.QuestionId == questionId && i.IsReviewItem))
        {
            int nextOrder = _items.Max(static i => i.OrderIndex) + 1;
            appendedReview = new ReflexSessionItem(
                Guid.NewGuid(),
                Id,
                item.QuestionId,
                item.SignalTag,
                clusterIndex: 3,
                orderIndex: nextOrder,
                phase: "Review",
                baseVerb: item.BaseVerb,
                isReviewItem: true,
                promptSentence: item.PromptSentence);
            _items.Add(appendedReview);
        }

        if (_items.All(static i => i.IsPassed))
        {
            Status = LearningSessionStatus.Completed;
            CompletedAtUtc = now;
        }

        return new ReflexAttemptOutcome(
            IsFirstAttempt: isFirstAttempt,
            ShouldRecordFailure: shouldRecordFailure,
            IsUnlockedNext: item.IsPassed,
            IsSessionCompleted: Status == LearningSessionStatus.Completed,
            AppendedReviewItem: appendedReview);
    }
}
