using Errify.SharedKernel.Domain;

namespace Errify.Learning.Domain.Entities;

public sealed class ReflexSessionItem : Entity
{
    private ReflexSessionItem()
    {
    }

    internal ReflexSessionItem(
        Guid id,
        Guid sessionId,
        Guid questionId,
        string signalTag,
        int clusterIndex,
        int orderIndex)
        : base(id)
    {
        SessionId = sessionId;
        QuestionId = questionId;
        SignalTag = string.IsNullOrWhiteSpace(signalTag) ? "general" : signalTag.Trim();
        ClusterIndex = clusterIndex;
        OrderIndex = orderIndex;
    }

    public Guid SessionId { get; private set; }

    public Guid QuestionId { get; private set; }

    public string SignalTag { get; private set; } = string.Empty;

    public int ClusterIndex { get; private set; }

    public int OrderIndex { get; private set; }

    public int AttemptCount { get; private set; }

    public bool? FirstAttemptCorrect { get; private set; }

    public bool FirstAttemptFailureRecorded { get; private set; }

    public bool IsPassed { get; private set; }

    public DateTimeOffset? PassedAtUtc { get; private set; }

    internal void RecordAttempt(bool isCorrect, bool recordFirstFailure, DateTimeOffset now)
    {
        if (AttemptCount == 0)
        {
            FirstAttemptCorrect = isCorrect;
        }

        AttemptCount++;

        if (recordFirstFailure)
        {
            FirstAttemptFailureRecorded = true;
        }

        if (isCorrect)
        {
            IsPassed = true;
            PassedAtUtc = now;
        }
    }
}
