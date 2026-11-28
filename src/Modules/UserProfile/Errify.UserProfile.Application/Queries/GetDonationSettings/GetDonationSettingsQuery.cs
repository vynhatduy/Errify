using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using Errify.UserProfile.Application.Abstractions;
using Errify.UserProfile.Application.Models;
using Errify.UserProfile.Domain.Entities;

namespace Errify.UserProfile.Application.Queries.GetDonationSettings;

public sealed record GetDonationSettingsQuery : IRequest<Result<DonationSettingsDto>>;

public sealed class GetDonationSettingsQueryHandler
    : IRequestHandler<GetDonationSettingsQuery, Result<DonationSettingsDto>>
{
    private readonly IDonationSettingsRepository _repository;

    public GetDonationSettingsQueryHandler(IDonationSettingsRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<DonationSettingsDto>> HandleAsync(
        GetDonationSettingsQuery query,
        CancellationToken cancellationToken = default)
    {
        DonationSettings? settings = await _repository.GetAsync(cancellationToken).ConfigureAwait(false);
        if (settings is null)
        {
            return Result.Success(new DonationSettingsDto(
                IsEnabled: false,
                BankName: string.Empty,
                AccountNumber: string.Empty,
                AccountHolder: string.Empty,
                QrImageUrl: string.Empty,
                Message: string.Empty,
                UpdatedAtUtc: null));
        }

        return Result.Success(new DonationSettingsDto(
            settings.IsEnabled,
            settings.BankName,
            settings.AccountNumber,
            settings.AccountHolder,
            settings.QrImageUrl,
            settings.Message,
            settings.UpdatedAtUtc));
    }
}
