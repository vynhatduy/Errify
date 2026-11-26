namespace Errify.Web.Models;

public enum NotificationTypeView
{
    System = 0,
    Gamification = 1,
    AdaptiveLearning = 2
}

public sealed record NotificationViewModel(
    Guid Id,
    Guid UserId,
    string Title,
    string Message,
    NotificationTypeView Type,
    bool IsRead,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ReadAtUtc);

public static class NotificationNavigationHelper
{
    public static string GetTargetRoute(NotificationTypeView type)
    {
        return type switch
        {
            NotificationTypeView.AdaptiveLearning => "/review",
            NotificationTypeView.Gamification => "/practice",
            _ => "/"
        };
    }
}
