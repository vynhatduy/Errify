using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Models;
using Errify.Identity.Contracts;
using Errify.Identity.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Errify.Identity.Infrastructure.Notifications;

internal sealed class IdentityEmailGateway : IIdentityEmailGateway
{
    private readonly IIdentityRepository _repository;
    private readonly IIdentitySettingsProvider _settingsProvider;
    private readonly ISmtpEmailSender _smtpEmailSender;
    private readonly ILogger<IdentityEmailGateway> _logger;

    public IdentityEmailGateway(
        IIdentityRepository repository,
        IIdentitySettingsProvider settingsProvider,
        ISmtpEmailSender smtpEmailSender,
        ILogger<IdentityEmailGateway> logger)
    {
        _repository = repository;
        _settingsProvider = settingsProvider;
        _smtpEmailSender = smtpEmailSender;
        _logger = logger;
    }

    public async Task<UserEmailContact?> GetUserEmailContactAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        User? user = await _repository.FindByIdAsync(userId, cancellationToken).ConfigureAwait(false);
        if (user is null || string.IsNullOrWhiteSpace(user.Email))
        {
            return null;
        }

        string displayName = string.IsNullOrWhiteSpace(user.DisplayName)
            ? user.Email
            : user.DisplayName;

        return new UserEmailContact(user.Id, user.Email, displayName);
    }

    public async Task SendEmailAsync(
        string toEmail,
        string subject,
        string htmlBody,
        string plainTextBody,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(toEmail))
        {
            return;
        }

        EffectiveIdentitySettings settings = await _settingsProvider
            .GetEffectiveSettingsAsync(cancellationToken)
            .ConfigureAwait(false);

        if (!settings.IsSmtpConfigured)
        {
            _logger.LogDebug(
                "SMTP is not configured; skipped sending notification email '{Subject}' to {Recipient}.",
                subject,
                toEmail);
            return;
        }

        await _smtpEmailSender.SendAsync(
            settings,
            toEmail,
            subject,
            htmlBody,
            plainTextBody,
            cancellationToken).ConfigureAwait(false);
    }
}
