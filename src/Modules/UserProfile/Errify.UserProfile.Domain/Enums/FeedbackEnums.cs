namespace Errify.UserProfile.Domain.Enums;

public enum FeedbackCategory
{
    BugReport = 1,
    FeatureRequest = 2,
    QuestionIssue = 3,
    UiUx = 4,
    Other = 5
}

public enum FeedbackStatus
{
    New = 1,
    InReview = 2,
    Resolved = 3,
    Rejected = 4
}
