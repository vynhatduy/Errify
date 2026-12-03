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
            await _smtpEmailSender.SendAsync(
                settings,
                request.TargetEmail.Trim(),
                "[Errify] Kiểm tra cấu hình SMTP gửi mã OTP",
                "<p>Đây là email kiểm tra cấu hình SMTP từ <strong>Errify Admin Console</strong>.</p><p>Nếu bạn nhận được email này, hệ thống đã sẵn sàng gửi mã OTP xác thực.</p>",
                "Day la email kiem tra cau hinh SMTP tu Errify Admin Console. Neu ban nhan duoc email nay, he thong da san sang gui ma OTP xac thuc.",
                cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch
        {
            return Result.Failure(IdentityErrors.EmailSendFailed);
        }
    }
}
