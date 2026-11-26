using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.ErrorAnalysis.Domain.Entities;

public sealed class UserErrorRecord : AggregateRoot
{
    private UserErrorRecord()
    {
    }

    private UserErrorRecord(
        Guid id,
        Guid userId,
        string errorPatternCode,
        DateTimeOffset now)
        : base(id)
    {
        UserId = userId;
        ErrorPatternCode = errorPatternCode;
        FailedCount = 1;
        LastFailedAtUtc = now;
        CreatedAtUtc = now;
    }

    public Guid UserId { get; private set; }

    public string ErrorPatternCode { get; private set; } = string.Empty;

    public int FailedCount { get; private set; }

    public DateTimeOffset LastFailedAtUtc { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static UserErrorRecord Create(
        Guid id,
        Guid userId,
        string errorPatternCode,
        DateTimeOffset now)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("ErrorAnalysis.InvalidRecordId", "UserErrorRecord Id cannot be empty.");
        }

        if (userId == Guid.Empty)
        {
            throw new DomainException("ErrorAnalysis.InvalidUserId", "User Id cannot be empty.");
        }

        string validatedCode = TaxonomyValidation.RequireValidCode(
            (errorPatternCode ?? string.Empty).Trim(),
            "ErrorAnalysis");

        return new UserErrorRecord(id, userId, validatedCode, now);
    }

    public void RecordFailure(DateTimeOffset failedAtUtc)
    {
        FailedCount++;
        LastFailedAtUtc = failedAtUtc;
    }
}
