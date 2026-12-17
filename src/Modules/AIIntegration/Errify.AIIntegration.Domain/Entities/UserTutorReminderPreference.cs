using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.AIIntegration.Domain.Entities;

public sealed class UserTutorReminderPreference : Entity
{
    private UserTutorReminderPreference()
    {
    }

    private UserTutorReminderPreference(
        Guid id,
        Guid userId,
        bool enabled,
        string reminderTimeLocal,
        string timeZoneId,
        DateTimeOffset now)
        : base(id)
    {
        UserId = userId;
        Enabled = enabled;
        ReminderTimeLocal = reminderTimeLocal;
        TimeZoneId = timeZoneId;
        UpdatedAtUtc = now;
    }

    public Guid UserId { get; private set; }

    public bool Enabled { get; private set; }

    public string ReminderTimeLocal { get; private set; } = "20:00";

    public string TimeZoneId { get; private set; } = "Asia/Ho_Chi_Minh";

    public DateOnly? LastCompletedPlanDate { get; private set; }

    public int CompletedPlanDays { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static UserTutorReminderPreference Create(
        Guid id,
        Guid userId,
        bool enabled,
        string reminderTimeLocal,
        string? timeZoneId,
        DateTimeOffset now)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException("TutorReminder.InvalidUserId", "User Id cannot be empty.");
        }

        string safeTime = ValidateTime(reminderTimeLocal);
        string safeTz = string.IsNullOrWhiteSpace(timeZoneId) ? "Asia/Ho_Chi_Minh" : timeZoneId.Trim();
        return new UserTutorReminderPreference(id, userId, enabled, safeTime, safeTz, now);
    }

    public void Update(bool enabled, string reminderTimeLocal, string? timeZoneId, DateTimeOffset now)
    {
        Enabled = enabled;
        ReminderTimeLocal = ValidateTime(reminderTimeLocal);
        if (!string.IsNullOrWhiteSpace(timeZoneId))
        {
            TimeZoneId = timeZoneId.Trim();
        }

        UpdatedAtUtc = now;
    }

    public bool MarkPlanCompleted(DateOnly today, DateTimeOffset now)
    {
        if (LastCompletedPlanDate == today)
        {
            return false;
        }

        LastCompletedPlanDate = today;
        CompletedPlanDays++;
        UpdatedAtUtc = now;
        return true;
    }

    private static string ValidateTime(string timeLocal)
    {
        string trimmed = (timeLocal ?? string.Empty).Trim();
        if (!TimeOnly.TryParseExact(trimmed, "HH:mm", out TimeOnly parsed))
        {
            throw new DomainException("TutorReminder.InvalidTime", "Giờ nhắc phải theo định dạng HH:mm (ví dụ 20:00).");
        }

        return parsed.ToString("HH:mm");
    }
}
