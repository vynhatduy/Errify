using Errify.Learning.Domain.Enums;
using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.Learning.Domain.Entities;

public sealed class SessionQuestion : Entity
{
    private SessionQuestion()
    {
    }

    internal SessionQuestion(
        Guid id,
        Guid sessionId,
        Guid questionId,
        int orderIndex)
        : base(id)
    {
        SessionId = sessionId;
        QuestionId = questionId;
        OrderIndex = orderIndex;
        Status = SessionQuestionStatus.Pending;
    }

    public Guid SessionId { get; private set; }

    public Guid QuestionId { get; private set; }

    public int OrderIndex { get; private set; }

    public SessionQuestionStatus Status { get; private set; }

    public Guid? SubmittedAnswerOptionId { get; private set; }

    public DateTimeOffset? AnsweredAtUtc { get; private set; }

    internal void MarkAnswered(Guid submittedAnswerOptionId, bool isCorrect, DateTimeOffset now)
    {
        if (Status != SessionQuestionStatus.Pending)
        {
            throw new DomainException(
                "Learning.QuestionAlreadyAnswered",
                "This question has already been answered in the session.");
        }

        if (submittedAnswerOptionId == Guid.Empty)
        {
            throw new DomainException(
                "Learning.InvalidAnswerOption",
                "Submitted answer option Id cannot be empty.");
        }

        SubmittedAnswerOptionId = submittedAnswerOptionId;
        Status = isCorrect ? SessionQuestionStatus.Correct : SessionQuestionStatus.Incorrect;
        AnsweredAtUtc = now;
    }
}
