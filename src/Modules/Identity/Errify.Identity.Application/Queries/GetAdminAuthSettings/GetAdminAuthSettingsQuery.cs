using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Models;
using Errify.Identity.Application.Security;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Queries.GetAdminAuthSettings;

public sealed record GetAdminAuthSettingsQuery : IRequest<Result<AdminAuthSettingsDto>>;

public sealed class GetAdminAuthSettingsQueryHandler
    : IRequestHandler<GetAdminAuthSettingsQuery, Result<AdminAuthSettingsDto>>
{
    private readonly IIdentityRepository _repository;
    private readonly IIdentitySettingsProvider _settingsProvider;

    public GetAdminAuthSettingsQueryHandler(
        IIdentityRepository repository,
        IIdentitySettingsProvider settingsProvider)
    {
        _repository = repository;
        _settingsProvider = settingsProvider;
    }

    public async Task<Result<AdminAuthSettingsDto>> HandleAsync(
        GetAdminAuthSettingsQuery request,
        CancellationToken cancellationToken = default)
    {
        EffectiveIdentitySettings effective = await _settingsProvider
            .GetEffectiveSettingsAsync(cancellationToken)
            .ConfigureAwait(false);

        IdentityAuthSettings? stored = await _repository
            .GetAuthSettingsAsync(cancellationToken)
            .ConfigureAwait(false);

        bool hasPassword = !string.IsNullOrWhiteSpace(effective.SmtpPassword);
        return Result.Success(new AdminAuthSettingsDto(
            effective.RequireEmailVerification,
            effective.SmtpHost,
            effective.SmtpPort,
            effective.SmtpUseSsl,
            effective.SmtpUsername,
            hasPassword,
            hasPassword ? OtpCodeGenerator.MaskSecret(effective.SmtpPassword) : null,
            effective.SmtpFromEmail,
            effective.SmtpFromName,
            effective.IsSmtpConfigured,
            stored?.UpdatedAtUtc));
    }
}
