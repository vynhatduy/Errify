using Errify.SharedKernel.Domain;

namespace Errify.UserProfile.Domain.Entities;

public sealed class DonationSettings : AggregateRoot
{
    public static readonly Guid FixedId = new("22222222-2222-2222-2222-222222222222");

    private DonationSettings()
    {
    }

    private DonationSettings(
        bool isEnabled,
        string bankName,
        string accountNumber,
        string accountHolder,
        string qrImageUrl,
        string message,
        DateTimeOffset now,
        Guid? updatedByUserId)
        : base(FixedId)
    {
        IsEnabled = isEnabled;
        BankName = bankName;
        AccountNumber = accountNumber;
        AccountHolder = accountHolder;
        QrImageUrl = qrImageUrl;
        Message = message;
        UpdatedAtUtc = now;
        UpdatedByUserId = updatedByUserId;
    }

    public bool IsEnabled { get; private set; }

    public string BankName { get; private set; } = string.Empty;

    public string AccountNumber { get; private set; } = string.Empty;

    public string AccountHolder { get; private set; } = string.Empty;

    public string QrImageUrl { get; private set; } = string.Empty;

    public string Message { get; private set; } = string.Empty;

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public Guid? UpdatedByUserId { get; private set; }

    public static DonationSettings Create(
        bool isEnabled,
        string bankName,
        string accountNumber,
        string accountHolder,
        string qrImageUrl,
        string message,
        DateTimeOffset now,
        Guid? updatedByUserId)
    {
        return new DonationSettings(
            isEnabled,
            bankName,
            accountNumber,
            accountHolder,
            qrImageUrl,
            message,
            now,
            updatedByUserId);
    }

    public void Update(
        bool isEnabled,
        string bankName,
        string accountNumber,
        string accountHolder,
        string qrImageUrl,
        string message,
        DateTimeOffset now,
        Guid? updatedByUserId)
    {
        IsEnabled = isEnabled;
        BankName = bankName;
        AccountNumber = accountNumber;
        AccountHolder = accountHolder;
        QrImageUrl = qrImageUrl;
        Message = message;
        UpdatedAtUtc = now;
        UpdatedByUserId = updatedByUserId;
    }
}
