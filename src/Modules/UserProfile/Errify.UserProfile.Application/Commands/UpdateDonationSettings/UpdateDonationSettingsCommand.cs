using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using Errify.UserProfile.Application.Abstractions;
using Errify.UserProfile.Application.Models;
using Errify.UserProfile.Domain.Entities;

namespace Errify.UserProfile.Application.Commands.UpdateDonationSettings;

public sealed record UpdateDonationSettingsCommand(
    bool IsEnabled,
    string BankName,
    string AccountNumber,
    string? AccountHolder,
    string? QrImageUrl,
    string? Message,
    Guid? UpdatedByUserId) : IRequest<Result<DonationSettingsDto>>;

public sealed class UpdateDonationSettingsCommandHandler
    : IRequestHandler<UpdateDonationSettingsCommand, Result<DonationSettingsDto>>
{
    private const int MaxQrImageLength = 750_000;

    private static readonly string[] AllowedDataUriPrefixes =
    [
        "data:image/png;base64,",
        "data:image/jpeg;base64,",
        "data:image/jpg;base64,",
        "data:image/webp;base64,"
    ];

    private readonly IDonationSettingsRepository _repository;
    private readonly IUserProfileUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public UpdateDonationSettingsCommandHandler(
        IDonationSettingsRepository repository,
        IUserProfileUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<DonationSettingsDto>> HandleAsync(
        UpdateDonationSettingsCommand command,
        CancellationToken cancellationToken = default)
    {
        string bankName = (command.BankName ?? string.Empty).Trim();
        string accountNumber = (command.AccountNumber ?? string.Empty).Trim();
        string accountHolder = (command.AccountHolder ?? string.Empty).Trim();
        string qrImageUrl = (command.QrImageUrl ?? string.Empty).Trim();
        string message = (command.Message ?? string.Empty).Trim();

        if (bankName.Length > 128 || (command.IsEnabled && string.IsNullOrWhiteSpace(bankName)))
        {
            return Result.Failure<DonationSettingsDto>(UserProfileErrors.InvalidDonationBankName);
        }

        if (accountNumber.Length > 64 || (command.IsEnabled && string.IsNullOrWhiteSpace(accountNumber)))
        {
            return Result.Failure<DonationSettingsDto>(UserProfileErrors.InvalidDonationAccountNumber);
        }

        if (accountHolder.Length > 128 || message.Length > 500)
        {
            return Result.Failure<DonationSettingsDto>(UserProfileErrors.DonationFieldTooLong);
        }

        if (!IsValidQrImage(qrImageUrl))
        {
            return Result.Failure<DonationSettingsDto>(UserProfileErrors.InvalidDonationQrImage);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        DonationSettings? existing = await _repository.GetAsync(cancellationToken).ConfigureAwait(false);

        if (existing is null)
        {
            existing = DonationSettings.Create(
                command.IsEnabled,
                bankName,
                accountNumber,
                accountHolder,
                qrImageUrl,
                message,
                now,
                command.UpdatedByUserId);

            await _repository.AddAsync(existing, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            existing.Update(
                command.IsEnabled,
                bankName,
                accountNumber,
                accountHolder,
                qrImageUrl,
                message,
                now,
                command.UpdatedByUserId);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(new DonationSettingsDto(
            existing.IsEnabled,
            existing.BankName,
            existing.AccountNumber,
            existing.AccountHolder,
            existing.QrImageUrl,
            existing.Message,
            existing.UpdatedAtUtc));
    }

    private static bool IsValidQrImage(string qrImageUrl)
    {
        if (string.IsNullOrEmpty(qrImageUrl))
        {
            return true;
        }

        if (qrImageUrl.Length > MaxQrImageLength)
        {
            return false;
        }

        foreach (string prefix in AllowedDataUriPrefixes)
        {
            if (qrImageUrl.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                qrImageUrl.Length > prefix.Length)
            {
                return true;
            }
        }

        if (Uri.TryCreate(qrImageUrl, UriKind.Absolute, out Uri? uri))
        {
            return string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }
}
