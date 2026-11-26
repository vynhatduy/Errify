using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.Identity.Domain.Entities;

public sealed class EmailVerificationToken : Entity
{
    private EmailVerificationToken()
    {
    }

    public EmailVerificationToken(
        Guid id,
        Guid userId,
        string tokenHash,
        DateTimeOffset createdAtUtc,
        DateTimeOffset expiresAtUtc)
        : base(id)
    {
        if (id == Guid.Empty || userId == Guid.Empty)
        {
            throw new DomainException("Identity.InvalidVerificationTokenState", "Token identifiers cannot be empty.");
        }

        if (string.IsNullOrWhiteSpace(tokenHash))
        {
            throw new DomainException("Identity.InvalidVerificationTokenHash", "Verification token hash cannot be empty.");
        }

        UserId = userId;
        TokenHash = tokenHash;
        CreatedAtUtc = createdAtUtc;
        ExpiresAtUtc = expiresAtUtc;
    }

    public Guid UserId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset ExpiresAtUtc { get; private set; }

    public DateTimeOffset? UsedAtUtc { get; private set; }

    public bool IsUsed => UsedAtUtc is not null;

    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAtUtc;

    public void MarkUsed(DateTimeOffset now)
    {
        if (IsUsed)
        {
            return;
        }

        UsedAtUtc = now;
    }
}
