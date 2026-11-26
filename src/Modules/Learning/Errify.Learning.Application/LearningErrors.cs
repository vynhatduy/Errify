using Errify.SharedKernel.Results;

namespace Errify.Learning.Application;

public static class LearningErrors
{
    public static readonly Error SessionNotFound = new(
        "Learning.SessionNotFound",
        "The requested learning session was not found.");

    public static readonly Error ForbiddenSessionAccess = new(
        "Learning.ForbiddenSessionAccess",
        "You do not have permission to access this learning session.");

    public static readonly Error InvalidQuestionCount = new(
        "Learning.InvalidQuestionCount",
        "QuestionCount must be between 1 and 50.");

    public static readonly Error InsufficientQuestionsAvailable = new(
        "Learning.InsufficientQuestionsAvailable",
        "There are not enough questions available in QuestionBank to start this session.");

    public static readonly Error InvalidAnswerOption = new(
        "Learning.InvalidAnswerOption",
        "The specified question or answer option was not found.");

    public static readonly Error ConcurrencyConflict = new(
        "Learning.ConcurrencyConflict",
        "The session was updated concurrently. Please retry.");
}
