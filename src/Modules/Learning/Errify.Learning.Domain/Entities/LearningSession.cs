using Errify.Learning.Domain.Enums;
using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.Learning.Domain.Entities;

public sealed class LearningSession : AggregateRoot
{
    private readonly List<SessionQuestion> _questions = [];

    private LearningSession()
    {
    }

    private LearningSession(
        Guid id,
        Guid userId,
        DateTimeOffset startedAtUtc)
        : base(id)
    {
        UserId = userId;
        Status = LearningSessionStatus.Active;
        Score = 0;
        StartedAtUtc = startedAtUtc;
    }

    public Guid UserId { get; private set; }

    public LearningSessionStatus Status { get; private set; }

    public int Score { get; private set; }

    public DateTimeOffset StartedAtUtc { get; private set; }

    public DateTimeOffset? CompletedAtUtc { get; private set; }

    public IReadOnlyCollection<SessionQuestion> Questions => _questions.AsReadOnly();

    public static LearningSession Start(
        Guid id,
        Guid userId,
        IEnumerable<Guid> questionIds,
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

        ArgumentNullException.ThrowIfNull(questionIds);
        List<Guid> ids = questionIds.ToList();

        if (ids.Count == 0)
        {
            throw new DomainException("Learning.EmptyQuestionList", "A learning session requires at least one question.");
        }

        var seen = new HashSet<Guid>();
        var session = new LearningSession(id, userId, now);

        for (int index = 0; index < ids.Count; index++)
        {
            Guid questionId = ids[index];
            if (questionId == Guid.Empty)
            {
                throw new DomainException("Learning.InvalidQuestionId", "Question Id cannot be empty.");
            }

            if (!seen.Add(questionId))
            {
                throw new DomainException(
                    "Learning.DuplicateQuestionInSession",
                    $"Question '{questionId}' appears more than once in the session.");
            }

            session._questions.Add(new SessionQuestion(Guid.NewGuid(), id, questionId, index));
        }

        return session;
    }

    public SessionQuestion SubmitAnswer(
        Guid questionId,
        Guid submittedAnswerOptionId,
        bool isCorrect,
        DateTimeOffset now)
    {
        if (Status == LearningSessionStatus.Completed)
        {
            throw new DomainException(
                "Learning.SessionAlreadyCompleted",
                "Cannot submit answers to a completed learning session.");
        }

        SessionQuestion? item = _questions.FirstOrDefault(q => q.QuestionId == questionId);
        if (item is null)
        {
            throw new DomainException(
                "Learning.QuestionNotInSession",
                "The specified question does not belong to this learning session.");
        }

        item.MarkAnswered(submittedAnswerOptionId, isCorrect, now);

        if (isCorrect)
        {
            Score++;
        }

        if (_questions.All(static q => q.Status != SessionQuestionStatus.Pending))
        {
            Status = LearningSessionStatus.Completed;
            CompletedAtUtc = now;
        }

        return item;
    }
}
