using Errify.SharedKernel.ClientMetadata;
using Errify.SharedKernel.Domain;

namespace Errify.Analytics.Domain.Entities;

/// <summary>
/// Nhật ký truy vết lượt truy cập gồm IP, thông tin máy/trình duyệt và tài khoản (nếu đã đăng nhập).
/// </summary>
public sealed class AccessTraceLog : Entity
{
    public const int MaxPathLength = 300;
    public const int MaxEmailLength = 320;

    private AccessTraceLog()
    {
    }

    public AccessTraceLog(
        Guid id,
        Guid visitorId,
        bool isAuthenticated,
        Guid? userId,
        string? userEmail,
        string? ipAddress,
        string? userAgent,
        string browser,
        string operatingSystem,
        string deviceType,
        string? path,
        DateTimeOffset occurredAtUtc)
        : base(id)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Trace id cannot be empty.", nameof(id));
        }

        if (visitorId == Guid.Empty)
        {
            throw new ArgumentException("VisitorId cannot be empty.", nameof(visitorId));
        }

        VisitorId = visitorId;
        IsAuthenticated = isAuthenticated;
        UserId = userId is { } uid && uid != Guid.Empty ? uid : null;
        UserEmail = NormalizeOptional(userEmail, MaxEmailLength);
        IpAddress = UserAgentParser.NormalizeIpAddress(ipAddress);
        UserAgent = UserAgentParser.NormalizeUserAgent(userAgent);
        Browser = NormalizeRequired(browser, ClientDeviceInfo.MaxFieldLength);
        OperatingSystem = NormalizeRequired(operatingSystem, ClientDeviceInfo.MaxFieldLength);
        DeviceType = NormalizeRequired(deviceType, ClientDeviceInfo.MaxDeviceTypeLength);
        Path = NormalizePath(path);
        OccurredAtUtc = occurredAtUtc.ToUniversalTime();
    }

    public Guid VisitorId { get; private set; }

    public Guid? UserId { get; private set; }

    public string? UserEmail { get; private set; }

    public bool IsAuthenticated { get; private set; }

    public string? IpAddress { get; private set; }

    public string? UserAgent { get; private set; }

    public string Browser { get; private set; } = "Unknown";

    public string OperatingSystem { get; private set; } = "Unknown";

    public string DeviceType { get; private set; } = "Unknown";

    public string Path { get; private set; } = "/";

    public DateTimeOffset OccurredAtUtc { get; private set; }

    private static string? NormalizeOptional(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private static string NormalizeRequired(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "Unknown";
        }

        string trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private static string NormalizePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "/";
        }

        string trimmed = path.Trim();
        if (!trimmed.StartsWith('/'))
        {
            trimmed = "/" + trimmed;
        }

        return trimmed.Length <= MaxPathLength ? trimmed : trimmed[..MaxPathLength];
    }
}
