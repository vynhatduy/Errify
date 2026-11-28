namespace Errify.UserProfile.Application.Models;

public sealed record DonationSettingsDto(
    bool IsEnabled,
    string BankName,
    string AccountNumber,
    string AccountHolder,
    string QrImageUrl,
    string Message,
    DateTimeOffset? UpdatedAtUtc);
