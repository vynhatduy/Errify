using Errify.Identity.Domain.Entities;

namespace Errify.Identity.Application.Models;

public sealed record UserSessionDto(
    Guid SessionId,
    string? LoginIpAddress,
    string? LastIpAddress,
    string? UserAgent,
    string Browser,
    string OperatingSystem,
    string DeviceType,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset LastSeenAtUtc,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset? RevokedAtUtc,
    string? RevocationReason,
    string Status,
    bool IsCurrent)
{
    public static UserSessionDto FromEntity(UserSession session, DateTimeOffset nowUtc, Guid? currentSessionId)
    {
        return new UserSessionDto(
            session.Id,
            session.LoginIpAddress,
            session.LastIpAddress,
            session.UserAgent,
            session.Browser,
            session.OperatingSystem,
            session.DeviceType,
            session.CreatedAtUtc,
            session.LastSeenAtUtc,
            session.ExpiresAtUtc,
            session.RevokedAtUtc,
            session.RevocationReason,
            session.GetStatus(nowUtc),
            currentSessionId.HasValue && currentSessionId.Value != Guid.Empty && session.Id == currentSessionId.Value);
    }
}
