using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Models;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Commands.TestAdminSmtpEmail;

public sealed record TestAdminSmtpEmailCommand(string TargetEmail) : IRequest<Result>;

public sealed class TestAdminSmtpEmailCommandHandler
    : IRequestHandler<TestAdminSmtpEmailCommand, Result>
{
    private readonly IIdentitySettingsProvider _settingsProvider;
    private readonly ISmtpEmailSender _smtpEmailSender;

    public TestAdminSmtpEmailCommandHandler(
        IIdentitySettingsProvider settingsProvider,
        ISmtpEmailSender smtpEmailSender)
    {
        _settingsProvider = settingsProvider;
        _smtpEmailSender = smtpEmailSender;
    }

    public async Task<Result> HandleAsync(
        TestAdminSmtpEmailCommand request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.TargetEmail))
        {
            return Result.Failure(IdentityErrors.InvalidPersonalInfo);
        }

        EffectiveIdentitySettings settings = await _settingsProvider
            .GetEffectiveSettingsAsync(cancellationToken)
            .ConfigureAwait(false);

        if (!settings.IsSmtpConfigured)
        {
            return Result.Failure(IdentityErrors.SmtpNotConfigured);
        }

        try
        {
            await _smtpEmailSender.SendTestEmailAsync(
                settings,
                request.TargetEmail.Trim(),
                cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch
        {
            return Result.Failure(IdentityErrors.EmailSendFailed);
        }
    }
}
