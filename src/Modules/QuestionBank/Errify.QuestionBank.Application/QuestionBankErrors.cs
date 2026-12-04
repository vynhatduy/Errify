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

    public static readonly Error ReflexBatchTooLarge = new(
        "QuestionBank.ReflexBatchTooLarge",
        "A single reflex import batch cannot exceed 1200 questions.");

    public static readonly Error InvalidGenerateCount = new(
        "QuestionBank.InvalidGenerateCount",
        "Question generation count must be between 1 and 100.");

    public static readonly Error MissingErrorPattern = new(
        "QuestionBank.MissingErrorPattern",
        "At least one ErrorPatternCode must be provided.");

    public static readonly Error SampleSeedAlreadyImported = new(
        "QuestionBank.SampleSeedAlreadyImported",
        "Dữ liệu mẫu đã được nhập trước đó. Thao tác này chỉ được thực hiện một lần.");

    public static readonly Error SampleSeedInvalid = new(
        "QuestionBank.SampleSeedInvalid",
        "Bộ dữ liệu mẫu không vượt qua kiểm tra tính hợp lệ và logic.");
}
