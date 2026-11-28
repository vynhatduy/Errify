using System.Text.RegularExpressions;
using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.UserProfile.Domain.Entities;

public sealed partial class DonationRecord : AggregateRoot
{
    private DonationRecord()
    {
    }

    private DonationRecord(
        Guid id,
        string donorName,
        string normalizedDonorKey,
        long totalAmountVnd,
        int donationCount,
        string? lastNote,
        DateTimeOffset now,
        Guid? updatedByUserId)
        : base(id)
    {
        DonorName = donorName;
        NormalizedDonorKey = normalizedDonorKey;
        TotalAmountVnd = totalAmountVnd;
        DonationCount = donationCount;
        LastNote = lastNote;
        LastDonatedAtUtc = now;
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
        UpdatedByUserId = updatedByUserId;
    }

    public string DonorName { get; private set; } = string.Empty;

    public string NormalizedDonorKey { get; private set; } = string.Empty;

    public long TotalAmountVnd { get; private set; }

    public int DonationCount { get; private set; }

    public string? LastNote { get; private set; }

    public DateTimeOffset LastDonatedAtUtc { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public Guid? UpdatedByUserId { get; private set; }

    public static string NormalizeDonorKey(string? donorName)
    {
        if (string.IsNullOrWhiteSpace(donorName))
        {
            return string.Empty;
        }

        string collapsed = WhitespaceRegex().Replace(donorName.Trim(), " ");
        return collapsed.ToLowerInvariant();
    }

    public static DonationRecord Create(
        Guid id,
        string donorName,
        long amountVnd,
        string? note,
        Guid? updatedByUserId,
        DateTimeOffset now)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("DonationRecord.InvalidId", "Donation record Id cannot be empty.");
        }

        string cleanedName = ValidateAndCleanName(donorName);
        if (amountVnd <= 0)
        {
            throw new DomainException("DonationRecord.InvalidAmount", "Số tiền ủng hộ phải lớn hơn 0.");
        }

        string normalizedKey = NormalizeDonorKey(cleanedName);
        string? cleanedNote = CleanNote(note);

        return new DonationRecord(
            id,
            cleanedName,
            normalizedKey,
            amountVnd,
            donationCount: 1,
            cleanedNote,
            now,
            updatedByUserId);
    }

    public void AddContribution(
        long amountVnd,
        string? note,
        Guid? updatedByUserId,
        DateTimeOffset now)
    {
        if (amountVnd <= 0)
        {
            throw new DomainException("DonationRecord.InvalidAmount", "Số tiền ủng hộ cộng thêm phải lớn hơn 0.");
        }

        TotalAmountVnd = checked(TotalAmountVnd + amountVnd);
        DonationCount++;

        string? cleanedNote = CleanNote(note);
        if (!string.IsNullOrWhiteSpace(cleanedNote))
        {
            LastNote = cleanedNote;
        }

        LastDonatedAtUtc = now;
        UpdatedAtUtc = now;
        UpdatedByUserId = updatedByUserId;
    }

    public void UpdateDetails(
        string donorName,
        long totalAmountVnd,
        int donationCount,
        string? lastNote,
        Guid? updatedByUserId,
        DateTimeOffset now)
    {
        string cleanedName = ValidateAndCleanName(donorName);
        if (totalAmountVnd <= 0)
        {
            throw new DomainException("DonationRecord.InvalidAmount", "Tổng số tiền ủng hộ phải lớn hơn 0.");
        }

        if (donationCount < 1)
        {
            throw new DomainException("DonationRecord.InvalidCount", "Số lượt ủng hộ phải ít nhất là 1.");
        }

        DonorName = cleanedName;
        NormalizedDonorKey = NormalizeDonorKey(cleanedName);
        TotalAmountVnd = totalAmountVnd;
        DonationCount = donationCount;
        LastNote = CleanNote(lastNote);
        UpdatedAtUtc = now;
        UpdatedByUserId = updatedByUserId;
    }

    private static string ValidateAndCleanName(string donorName)
    {
        if (string.IsNullOrWhiteSpace(donorName))
        {
            throw new DomainException("DonationRecord.EmptyDonorName", "Tên người ủng hộ không được để trống.");
        }

        string cleaned = WhitespaceRegex().Replace(donorName.Trim(), " ");
        if (cleaned.Length > 150)
        {
            throw new DomainException("DonationRecord.DonorNameTooLong", "Tên người ủng hộ tối đa 150 ký tự.");
        }

        return cleaned;
    }

    private static string? CleanNote(string? note)
    {
        if (string.IsNullOrWhiteSpace(note))
        {
            return null;
        }

        string trimmed = note.Trim();
        return trimmed.Length > 500 ? trimmed[..500] : trimmed;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
