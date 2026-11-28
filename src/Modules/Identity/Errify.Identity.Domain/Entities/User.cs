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

    public string? DisplayName { get; private set; }

    public string? Bio { get; private set; }

    public string? PhoneNumber { get; private set; }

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

    public void UpdatePersonalInfo(string? displayName, string? bio, string? phoneNumber)
    {
        string? normalizedDisplayName = NormalizeOptional(displayName);
        if (normalizedDisplayName is not null && normalizedDisplayName.Length > 100)
        {
            throw new DomainException("Identity.InvalidDisplayName", "Display name must not exceed 100 characters.");
        }

        string? normalizedBio = NormalizeOptional(bio);
        if (normalizedBio is not null && normalizedBio.Length > 300)
        {
            throw new DomainException("Identity.InvalidBio", "Bio must not exceed 300 characters.");
        }

        string? normalizedPhone = NormalizeOptional(phoneNumber);
        if (normalizedPhone is not null && normalizedPhone.Length > 32)
        {
            throw new DomainException("Identity.InvalidPhoneNumber", "Phone number must not exceed 32 characters.");
        }

        DisplayName = normalizedDisplayName;
        Bio = normalizedBio;
        PhoneNumber = normalizedPhone;
    }

    public void ChangePassword(string newPasswordHash)
    {
        if (string.IsNullOrWhiteSpace(newPasswordHash))
        {
            throw new DomainException("Identity.InvalidPasswordHash", "Password hash cannot be empty.");
        }

        PasswordHash = newPasswordHash;
    }

    private static string? NormalizeOptional(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Trim();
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
