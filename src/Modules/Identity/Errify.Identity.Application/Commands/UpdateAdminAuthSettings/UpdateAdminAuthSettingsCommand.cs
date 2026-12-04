using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Models;
using Errify.Identity.Application.Security;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Commands.UpdateAdminAuthSettings;

public sealed record UpdateAdminAuthSettingsCommand(
    bool RequireEmailVerification,
    string SmtpHost,
    int SmtpPort,
    bool SmtpUseSsl,
    string SmtpUsername,
    string? SmtpPassword,
    bool ClearSmtpPassword,
    string SmtpFromEmail,
    string SmtpFromName,
    Guid UpdatedByUserId) : IRequest<Result<AdminAuthSettingsDto>>;

public sealed class UpdateAdminAuthSettingsCommandHandler
    : IRequestHandler<UpdateAdminAuthSettingsCommand, Result<AdminAuthSettingsDto>>
{
    private readonly IIdentityRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdentitySettingsProvider _settingsProvider;
    private readonly IIdentitySecretProtector _secretProtector;
    private readonly TimeProvider _timeProvider;

    public UpdateAdminAuthSettingsCommandHandler(
        IIdentityRepository repository,
        IIdentityUnitOfWork unitOfWork,
        IIdentitySettingsProvider settingsProvider,
        IIdentitySecretProtector secretProtector,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _settingsProvider = settingsProvider;
        _secretProtector = secretProtector;
        _timeProvider = timeProvider;
    }

    public async Task<Result<AdminAuthSettingsDto>> HandleAsync(
        UpdateAdminAuthSettingsCommand request,
        CancellationToken cancellationToken = default)
    {
        IdentityAuthSettings? existing = await _repository
            .GetAuthSettingsAsync(cancellationToken)
            .ConfigureAwait(false);

        string? resolvedEncryptedPassword;
        if (request.ClearSmtpPassword)
        {
            resolvedEncryptedPassword = null;
        }
        else if (!string.IsNullOrWhiteSpace(request.SmtpPassword))
        {
            resolvedEncryptedPassword = _secretProtector.Protect(request.SmtpPassword.Trim());
        }
        else
        {
            resolvedEncryptedPassword = existing?.SmtpPasswordEncrypted;
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        if (existing is null)
        {
            existing = new IdentityAuthSettings(
                request.RequireEmailVerification,
                request.SmtpHost,
                request.SmtpPort,
                request.SmtpUseSsl,
                request.SmtpUsername,
                resolvedEncryptedPassword,
                request.SmtpFromEmail,
                request.SmtpFromName,
                now,
                request.UpdatedByUserId == Guid.Empty ? null : request.UpdatedByUserId);
        }
        else
        {
            existing.Update(
                request.RequireEmailVerification,
                request.SmtpHost,
                request.SmtpPort,
                request.SmtpUseSsl,
                request.SmtpUsername,
                resolvedEncryptedPassword,
                request.SmtpFromEmail,
                request.SmtpFromName,
                now,
                request.UpdatedByUserId == Guid.Empty ? null : request.UpdatedByUserId);
        }

        await _repository.UpsertAuthSettingsAsync(existing, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        _settingsProvider.Invalidate();

        EffectiveIdentitySettings effective = await _settingsProvider
            .GetEffectiveSettingsAsync(cancellationToken)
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
            existing.UpdatedAtUtc));
    }
}
