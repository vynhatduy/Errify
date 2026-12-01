namespace Errify.Analytics.Domain.Entities;

/// <summary>
/// Một khách (trình duyệt ẩn danh) trong một ngày UTC. Không lưu IP hay thông tin định danh.
/// </summary>
public sealed class VisitorDaily
{
    private VisitorDaily()
    {
    }

    public VisitorDaily(DateOnly day, Guid visitorId, bool isAuthenticated, DateTimeOffset nowUtc)
    {
        if (visitorId == Guid.Empty)
        {
            throw new ArgumentException("VisitorId cannot be empty.", nameof(visitorId));
        }

        Day = day;
        VisitorId = visitorId;
        PageViews = 1;
        IsAuthenticated = isAuthenticated;
        FirstSeenUtc = nowUtc;
        LastSeenUtc = nowUtc;
    }

    public DateOnly Day { get; private set; }

    public Guid VisitorId { get; private set; }

    public int PageViews { get; private set; }

    public bool IsAuthenticated { get; private set; }

    public DateTimeOffset FirstSeenUtc { get; private set; }

    public DateTimeOffset LastSeenUtc { get; private set; }

    public void RegisterPageView(bool isAuthenticated, DateTimeOffset nowUtc)
    {
        PageViews++;
        IsAuthenticated |= isAuthenticated;
        LastSeenUtc = nowUtc;
    }
}
