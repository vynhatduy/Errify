using System.Net.Mail;
using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.Identity.Domain.Entities;

public sealed class User : AggregateRoot
{
    public const int MaxFailedAccessAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private User()
    {
    }

    private User(
        Guid id,
        string email,
        string normalizedEmail,
        string passwordHash,
        string role,
        DateTimeOffset createdAtUtc)
        : base(id)
    {
        Email = email;
        NormalizedEmail = normalizedEmail;
        PasswordHash = passwordHash;
        Role = role;
        CreatedAtUtc = createdAtUtc;
    }

    public string Email { get; private set; } = string.Empty;

    public string NormalizedEmail { get; private set; } = string.Empty;

    public string PasswordHash { get; private set; } = string.Empty;

    public string Role { get; private set; } = UserRoles.Learner;

    public bool IsEmailVerified { get; private set; }

    public int FailedLoginAttempts { get; private set; }

    public DateTimeOffset? LockoutEndUtc { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static User Register(
        Guid id,
        string email,
        string passwordHash,
        DateTimeOffset now,
        string role = UserRoles.Learner)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("Identity.InvalidUserId", "User Id cannot be empty.");
        }

        string trimmedEmail = (email ?? string.Empty).Trim();
        if (!IsValidEmail(trimmedEmail))
        {
            throw new DomainException("Identity.InvalidEmail", "Email address format is invalid.");
        }

        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            throw new DomainException("Identity.InvalidPasswordHash", "Password hash cannot be empty.");
        }

        if (!UserRoles.IsValid(role))
        {
            throw new DomainException("Identity.InvalidRole", $"Role '{role}' is not supported.");
        }

        return new User(
            id,
            trimmedEmail,
            trimmedEmail.ToUpperInvariant(),
            passwordHash,
            role,
            now);
    }

    public void PromoteToAdmin()
    {
        Role = UserRoles.Admin;
    }

    public void SetRole(string role)
    {
        if (!UserRoles.IsValid(role))
        {
            throw new DomainException("Identity.InvalidRole", $"Role '{role}' is not supported.");
        }

        Role = role;
    }

    public void VerifyEmail()
    {
        IsEmailVerified = true;
    }

    public void SetEmailVerified(bool isVerified)
    {
        IsEmailVerified = isVerified;
    }

    public void LockOut(DateTimeOffset lockoutEndUtc)
    {
        LockoutEndUtc = lockoutEndUtc;
    }

    public bool IsLockedOut(DateTimeOffset now)
    {
        return LockoutEndUtc is not null && LockoutEndUtc > now;
    }

    public void RecordFailedLogin(DateTimeOffset now)
    {
        if (IsLockedOut(now))
        {
            return;
        }

        if (LockoutEndUtc is not null && LockoutEndUtc <= now)
        {
            FailedLoginAttempts = 0;
            LockoutEndUtc = null;
        }

        FailedLoginAttempts++;

        if (FailedLoginAttempts >= MaxFailedAccessAttempts)
        {
            LockoutEndUtc = now.Add(LockoutDuration);
        }
    }

    public void RecordSuccessfulLogin()
    {
        FailedLoginAttempts = 0;
        LockoutEndUtc = null;
    }

    private static bool IsValidEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Any(char.IsWhiteSpace))
        {
            return false;
        }

        if (!MailAddress.TryCreate(email, out MailAddress? parsed))
        {
            return false;
        }

        return string.Equals(parsed.Address, email, StringComparison.Ordinal)
            && parsed.Host.Contains('.', StringComparison.Ordinal);
    }
}
