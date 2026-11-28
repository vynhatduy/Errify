using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.QuestionBank.Domain.Entities;

public sealed class SampleSeedImport : AggregateRoot
{
    private SampleSeedImport()
    {
    }

    private SampleSeedImport(
        Guid id,
        string seedKey,
        Guid importedByUserId,
        string importedByEmail,
        DateTimeOffset importedAtUtc,
        int questionCount)
        : base(id)
    {
        SeedKey = seedKey;
        ImportedByUserId = importedByUserId;
        ImportedByEmail = importedByEmail;
        ImportedAtUtc = importedAtUtc;
        QuestionCount = questionCount;
    }

    public string SeedKey { get; private set; } = string.Empty;

    public Guid ImportedByUserId { get; private set; }

    public string ImportedByEmail { get; private set; } = string.Empty;

    public DateTimeOffset ImportedAtUtc { get; private set; }

    public int QuestionCount { get; private set; }

    public static SampleSeedImport Create(
        Guid id,
        string seedKey,
        Guid importedByUserId,
        string importedByEmail,
        DateTimeOffset importedAtUtc,
        int questionCount = 0)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("QuestionBank.InvalidSeedImportId", "SampleSeedImport Id cannot be empty.");
        }

        if (string.IsNullOrWhiteSpace(seedKey))
        {
            throw new DomainException("QuestionBank.InvalidSeedKey", "SeedKey cannot be empty.");
        }

        if (importedByUserId == Guid.Empty)
        {
            throw new DomainException("QuestionBank.InvalidImporter", "Importer user Id cannot be empty.");
        }

        if (questionCount < 0)
        {
            throw new DomainException("QuestionBank.InvalidQuestionCount", "QuestionCount cannot be negative.");
        }

        string normalizedEmail = string.IsNullOrWhiteSpace(importedByEmail)
            ? "admin@errify.local"
            : importedByEmail.Trim();

        if (normalizedEmail.Length > 256)
        {
            normalizedEmail = normalizedEmail[..256];
        }

        return new SampleSeedImport(
            id,
            seedKey.Trim(),
            importedByUserId,
            normalizedEmail,
            importedAtUtc,
            questionCount);
    }

    public void Complete(int questionCount)
    {
        if (questionCount < 0)
        {
            throw new DomainException("QuestionBank.InvalidQuestionCount", "QuestionCount cannot be negative.");
        }

        QuestionCount = questionCount;
    }
}
