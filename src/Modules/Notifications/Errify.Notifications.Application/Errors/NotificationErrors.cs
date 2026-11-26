using Errify.SharedKernel.Results;

namespace Errify.Notifications.Application.Errors;

public static class NotificationErrors
{
    public static readonly Error NotFound = new(
        "Notifications.NotFound",
        "Notification was not found.");

    public static readonly Error InvalidLimit = new(
        "Notifications.InvalidLimit",
        "Limit must be between 1 and 100.");
}
