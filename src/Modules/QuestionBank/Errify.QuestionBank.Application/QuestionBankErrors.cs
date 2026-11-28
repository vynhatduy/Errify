using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application;

public static class QuestionBankErrors
{
    public static readonly Error NotFound = new(
        "QuestionBank.NotFound",
        "The requested question was not found.");

    public static readonly Error InvalidJsonPayload = new(
        "QuestionBank.InvalidJsonPayload",
        "The provided JSON payload could not be parsed as question import data.");

    public static readonly Error EmptyImportBatch = new(
        "QuestionBank.EmptyImportBatch",
        "The import payload must contain at least one question.");

    public static readonly Error BatchTooLarge = new(
        "QuestionBank.BatchTooLarge",
        "A single contribution import batch cannot exceed 100 questions.");

    public static readonly Error InvalidGenerateCount = new(
        "QuestionBank.InvalidGenerateCount",
        "Question generation count must be between 1 and 100.");

    public static readonly Error MissingErrorPattern = new(
        "QuestionBank.MissingErrorPattern",
        "At least one ErrorPatternCode must be provided.");
}
