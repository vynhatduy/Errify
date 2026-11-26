using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.Identity.Domain.Entities;

public sealed class RefreshToken : Entity
{
    private RefreshToken()
    {
    }

    public RefreshToken(
        Guid id,
        Guid userId,
        Guid tokenFamilyId,
        string tokenHash,
        DateTimeOffset createdAtUtc,
        DateTimeOffset expiresAtUtc)
        : base(id)
    {
        if (id == Guid.Empty || userId == Guid.Empty || tokenFamilyId == Guid.Empty)
        {
            throw new DomainException("Identity.InvalidRefreshTokenState", "Token identifiers cannot be empty.");
        }

        if (string.IsNullOrWhiteSpace(tokenHash))
        {
            throw new DomainException("Identity.InvalidRefreshTokenHash", "Refresh token hash cannot be empty.");
        }

        if (expiresAtUtc <= createdAtUtc)
        {
            throw new DomainException("Identity.InvalidTokenExpiry", "Refresh token expiry must be in the future.");
        }

        UserId = userId;
        TokenFamilyId = tokenFamilyId;
        TokenHash = tokenHash;
        CreatedAtUtc = createdAtUtc;
        ExpiresAtUtc = expiresAtUtc;
    }

    public Guid UserId { get; private set; }

    public Guid TokenFamilyId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset ExpiresAtUtc { get; private set; }

    public DateTimeOffset? RevokedAtUtc { get; private set; }

    public Guid? ReplacedByTokenId { get; private set; }

    public string? RevocationReason { get; private set; }

    public bool IsRevoked => RevokedAtUtc is not null;

    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAtUtc;

    public bool IsActive(DateTimeOffset now) => !IsRevoked && !IsExpired(now);

    public void Revoke(DateTimeOffset now, string reason, Guid? replacedByTokenId = null)
    {
        if (IsRevoked)
        {
            return;
        }

        RevokedAtUtc = now;
        RevocationReason = string.IsNullOrWhiteSpace(reason) ? "Revoked" : reason;
        ReplacedByTokenId = replacedByTokenId;
    }
}
