using Errify.SharedKernel.Results;

namespace Errify.AdaptiveLearning.Application;

public static class AdaptiveLearningErrors
{
    public static readonly Error InvalidTargetCount = new(
        "AdaptiveLearning.InvalidTargetCount",
        "TargetQuestionCount must be between 1 and 20.");

    public static readonly Error NoUserErrorsRecorded = new(
        "AdaptiveLearning.NoUserErrorsRecorded",
        "No recorded error patterns exist for this learner yet.");

    public static readonly Error NoQuestionsAvailable = new(
        "AdaptiveLearning.NoQuestionsAvailable",
        "No matching questions were found in QuestionBank for the learner's top error patterns.");

    public static readonly Error QueueNotFoundForToday = new(
        "AdaptiveLearning.QueueNotFoundForToday",
        "No daily review queue has been generated for today.");

    public static readonly Error ReviewItemNotFound = new(
        "AdaptiveLearning.ReviewItemNotFound",
        "Không tìm thấy câu hỏi trong hàng đợi ôn tập.");

    public static readonly Error QuestionEvaluationFailed = new(
        "AdaptiveLearning.QuestionEvaluationFailed",
        "Không thể chấm đáp án cho câu hỏi này.");
}
