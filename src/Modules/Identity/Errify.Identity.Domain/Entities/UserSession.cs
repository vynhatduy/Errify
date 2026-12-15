using Errify.SharedKernel.ClientMetadata;
using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.Identity.Domain.Entities;

public sealed class UserSession : Entity
{
    private UserSession()
    {
    }

    public UserSession(
        Guid id,
        Guid userId,
        DateTimeOffset createdAtUtc,
        DateTimeOffset expiresAtUtc,
        string? ipAddress,
        string? userAgent,
        string browser,
        string operatingSystem,
        string deviceType)
        : base(id)
    {
        if (id == Guid.Empty || userId == Guid.Empty)
        {
            throw new DomainException("Identity.InvalidSessionState", "Session and user identifiers cannot be empty.");
        }

        if (expiresAtUtc <= createdAtUtc)
        {
            throw new DomainException("Identity.InvalidSessionExpiry", "Session expiry must be in the future.");
        }

        UserId = userId;
        LoginIpAddress = UserAgentParser.NormalizeIpAddress(ipAddress);
        LastIpAddress = LoginIpAddress;
        UserAgent = UserAgentParser.NormalizeUserAgent(userAgent);
        Browser = NormalizeField(browser, ClientDeviceInfo.MaxFieldLength);
        OperatingSystem = NormalizeField(operatingSystem, ClientDeviceInfo.MaxFieldLength);
        DeviceType = NormalizeField(deviceType, ClientDeviceInfo.MaxDeviceTypeLength);
        CreatedAtUtc = createdAtUtc;
        LastSeenAtUtc = createdAtUtc;
        ExpiresAtUtc = expiresAtUtc;
    }

    public Guid UserId { get; private set; }

    public string? LoginIpAddress { get; private set; }

    public string? LastIpAddress { get; private set; }

    public string? UserAgent { get; private set; }

    public string Browser { get; private set; } = "Unknown";

    public string OperatingSystem { get; private set; } = "Unknown";

    public string DeviceType { get; private set; } = "Unknown";

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset LastSeenAtUtc { get; private set; }

    public DateTimeOffset ExpiresAtUtc { get; private set; }

    public DateTimeOffset? RevokedAtUtc { get; private set; }

    public string? RevocationReason { get; private set; }

    public bool IsRevoked => RevokedAtUtc is not null;

    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAtUtc;

    public bool IsActive(DateTimeOffset now) => !IsRevoked && !IsExpired(now);

    public string GetStatus(DateTimeOffset now)
    {
        if (IsRevoked)
        {
            return "Revoked";
        }

        return IsExpired(now) ? "Expired" : "Active";
    }

    public void RecordActivity(
        DateTimeOffset nowUtc,
        DateTimeOffset newExpiresAtUtc,
        string? ipAddress,
        string? userAgent,
        string browser,
        string operatingSystem,
        string deviceType)
    {
        if (IsRevoked)
        {
            return;
        }

        LastSeenAtUtc = nowUtc;
        if (newExpiresAtUtc > ExpiresAtUtc)
        {
            ExpiresAtUtc = newExpiresAtUtc;
        }

        string? normalizedIp = UserAgentParser.NormalizeIpAddress(ipAddress);
        if (!string.IsNullOrWhiteSpace(normalizedIp))
        {
            LastIpAddress = normalizedIp;
        }

        string? normalizedUa = UserAgentParser.NormalizeUserAgent(userAgent);
        if (!string.IsNullOrWhiteSpace(normalizedUa))
        {
            UserAgent = normalizedUa;
            Browser = NormalizeField(browser, ClientDeviceInfo.MaxFieldLength);
            OperatingSystem = NormalizeField(operatingSystem, ClientDeviceInfo.MaxFieldLength);
            DeviceType = NormalizeField(deviceType, ClientDeviceInfo.MaxDeviceTypeLength);
        }
    }

    public void Revoke(DateTimeOffset nowUtc, string reason)
    {
        if (IsRevoked)
        {
            return;
        }

        RevokedAtUtc = nowUtc;
        RevocationReason = string.IsNullOrWhiteSpace(reason) ? "Revoked" : reason.Trim();
        if (RevocationReason.Length > 200)
        {
            RevocationReason = RevocationReason[..200];
        }
    }

    private static string NormalizeField(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "Unknown";
        }

        string trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
