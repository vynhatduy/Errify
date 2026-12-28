namespace Errify.Web.Services.Gamification;

public static class CardReviewScheduleHelper
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    public static int GetNextRememberedIntervalDays(int currentIntervalDays) => currentIntervalDays switch
    {
        < 1 => 1,
        1 => 3,
        < 7 => 7,
        _ => Math.Min(30, currentIntervalDays * 2)
    };

    public static string FormatRememberedButtonLabel(int currentIntervalDays, DateTimeOffset utcNow)
    {
        int nextDays = GetNextRememberedIntervalDays(currentIntervalDays);
        DateTimeOffset targetDate = utcNow.ToOffset(VietnamOffset).AddDays(nextDays);
        string dateText = targetDate.ToString("dd/MM");

        return nextDays == 1
            ? $"Đã nhớ — ôn lại ngày mai ({dateText})"
            : $"Đã nhớ — ôn lại sau {nextDays} ngày ({dateText})";
    }

    public static string FormatForgotButtonLabel(DateTimeOffset utcNow)
    {
        DateTimeOffset tomorrow = utcNow.ToOffset(VietnamOffset).AddDays(1);
        return $"Chưa nhớ — ôn lại ngày mai ({tomorrow:dd/MM})";
    }

    public static string FormatScheduledLabel(DateTimeOffset? nextReviewAtUtc, bool isDue, DateTimeOffset utcNow)
    {
        if (isDue || !nextReviewAtUtc.HasValue)
        {
            return "Hôm nay";
        }

        DateTimeOffset vnNow = utcNow.ToOffset(VietnamOffset);
        DateTimeOffset vnNext = nextReviewAtUtc.Value.ToOffset(VietnamOffset);
        int dayDiff = vnNext.Date.Subtract(vnNow.Date).Days;

        if (dayDiff <= 0)
        {
            return "Hôm nay";
        }

        if (dayDiff == 1)
        {
            return $"Ngày mai ({vnNext:dd/MM})";
        }

        return $"{dayDiff} ngày nữa ({vnNext:dd/MM})";
    }

    public static string FormatConfirmedToast(bool remembered, int reviewIntervalDays, DateTimeOffset? nextReviewAtUtc, DateTimeOffset utcNow)
    {
        string schedule = FormatScheduledLabel(nextReviewAtUtc, isDue: false, utcNow);
        if (!remembered)
        {
            return $"Đã đánh dấu Chưa nhớ — hẹn ôn lại: {schedule}.";
        }

        return reviewIntervalDays <= 1
            ? $"Đã đánh dấu Đã nhớ — hẹn ôn lại: {schedule}."
            : $"Đã đánh dấu Đã nhớ — hẹn ôn lại sau {reviewIntervalDays} ngày ({schedule}).";
    }
}
