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
        int orderIndex,
        string phase = "BlockedPast",
        string baseVerb = "",
        bool isReviewItem = false,
        string? promptSentence = null)
        : base(id)
    {
        SessionId = sessionId;
        QuestionId = questionId;
        SignalTag = string.IsNullOrWhiteSpace(signalTag) ? "general" : signalTag.Trim();
        ClusterIndex = clusterIndex;
        OrderIndex = orderIndex;
        Phase = string.IsNullOrWhiteSpace(phase) ? "BlockedPast" : phase.Trim();
        BaseVerb = (baseVerb ?? string.Empty).Trim();
        IsReviewItem = isReviewItem;
        PromptSentence = promptSentence;
    }

    public Guid SessionId { get; private set; }

    public Guid QuestionId { get; private set; }

    public string SignalTag { get; private set; } = string.Empty;

    public int ClusterIndex { get; private set; }

    public int OrderIndex { get; private set; }

    public string Phase { get; private set; } = "BlockedPast";

    public string BaseVerb { get; private set; } = string.Empty;

    public bool IsReviewItem { get; private set; }

    public int? ResponseTimeMs { get; private set; }

    public string? PromptSentence { get; private set; }

    public string? RecordedCorrectAnswer { get; private set; }

    public string? RecordedRuleVi { get; private set; }

    public int AttemptCount { get; private set; }

    public bool? FirstAttemptCorrect { get; private set; }

    public bool FirstAttemptFailureRecorded { get; private set; }

    public bool IsPassed { get; private set; }

    public DateTimeOffset? PassedAtUtc { get; private set; }

    internal void RecordAttempt(
        bool isCorrect,
        bool recordFirstFailure,
        DateTimeOffset now,
        int? responseTimeMs = null,
        string? promptSentence = null,
        string? correctAnswer = null,
        string? ruleVi = null)
    {
        if (AttemptCount == 0)
        {
            FirstAttemptCorrect = isCorrect;
            if (responseTimeMs is >= 0)
            {
                ResponseTimeMs = Math.Clamp(responseTimeMs.Value, 0, 120_000);
            }
        }

        AttemptCount++;

        if (recordFirstFailure)
        {
            FirstAttemptFailureRecorded = true;
            if (!string.IsNullOrWhiteSpace(promptSentence))
            {
                PromptSentence = promptSentence;
            }

            RecordedCorrectAnswer = correctAnswer;
            RecordedRuleVi = ruleVi;
        }

        if (isCorrect)
        {
            IsPassed = true;
            PassedAtUtc = now;
        }
    }
}
