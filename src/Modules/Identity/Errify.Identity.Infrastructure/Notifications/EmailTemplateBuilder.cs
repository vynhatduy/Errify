using Errify.Notifications.Contracts.Email;

namespace Errify.Identity.Infrastructure.Notifications;

public static class EmailTemplateBuilder
{
    public static ErrifyRenderedEmail BuildOtpVerification(
        string email,
        string verificationToken,
        string? verifyUrl = null)
    {
        var spec = new ErrifyEmailTemplateSpec(
            Subject: "[Errify] Mã OTP xác thực tài khoản",
            Preheader: $"Mã OTP xác thực Errify của bạn là {verificationToken} (hiệu lực 15 phút).",
            RecipientDisplayName: email,
            Headline: "Xác thực địa chỉ email",
            Paragraphs:
            [
                new ErrifyEmailParagraph(
                    [
                        new ErrifyEmailTextRun("Cảm ơn bạn đã đăng ký tài khoản tại "),
                        new ErrifyEmailTextRun("Errify", IsBold: true),
                        new ErrifyEmailTextRun(". Vui lòng sử dụng mã OTP 6 chữ số bên dưới để hoàn tất xác thực email của bạn:")
                    ])
            ],
            HighlightCodeLabel: "Mã xác thực OTP",
            HighlightCodeValue: verificationToken,
            SecurityNoticeLabel: "Thời hạn hiệu lực:",
            SecurityNoticeText: "Mã OTP có hiệu lực trong 15 phút. Tuyệt đối không chia sẻ mã này cho bất kỳ ai.",
            CtaText: string.IsNullOrWhiteSpace(verifyUrl) ? null : "Xác thực tài khoản ngay",
            CtaUrl: string.IsNullOrWhiteSpace(verifyUrl) ? null : verifyUrl,
            ClosingNote: "Nếu bạn không thực hiện đăng ký tài khoản Errify, bạn có thể bỏ qua email này một cách an toàn.");

        return ErrifyEmailLayoutBuilder.Render(spec);
    }

    public static string BuildOtpVerificationHtml(
        string email,
        string verificationToken,
        string? verifyUrl = null)
        => BuildOtpVerification(email, verificationToken, verifyUrl).HtmlBody;

    public static ErrifyRenderedEmail BuildPasswordReset(string email, string resetUrl)
    {
        var spec = new ErrifyEmailTemplateSpec(
            Subject: "[Errify] Liên kết đặt lại mật khẩu (hiệu lực 5 phút)",
            Preheader: "Yêu cầu đặt lại mật khẩu Errify — liên kết có hiệu lực trong 5 phút.",
            RecipientDisplayName: email,
            Headline: "Đặt lại mật khẩu của bạn",
            Paragraphs:
            [
                new ErrifyEmailParagraph(
                    [
                        new ErrifyEmailTextRun("Chúng tôi vừa nhận được yêu cầu đặt lại mật khẩu cho tài khoản "),
                        new ErrifyEmailTextRun("Errify", IsBold: true),
                        new ErrifyEmailTextRun(" của bạn. Nhấn vào nút bên dưới để thiết lập mật khẩu mới:")
                    ])
            ],
            SecurityNoticeLabel: "Lưu ý quan trọng:",
            SecurityNoticeText: "Liên kết này chỉ có hiệu lực trong 5 phút và chỉ sử dụng được 1 lần duy nhất.",
            CtaText: "Đặt lại mật khẩu ngay",
            CtaUrl: resetUrl,
            ClosingNote: "Nếu bạn không yêu cầu đặt lại mật khẩu, vui lòng bỏ qua email này — mật khẩu hiện tại của bạn vẫn được giữ nguyên an toàn.");

        return ErrifyEmailLayoutBuilder.Render(spec);
    }

    public static string BuildPasswordResetHtml(string email, string resetUrl)
        => BuildPasswordReset(email, resetUrl).HtmlBody;

    public static ErrifyRenderedEmail BuildSmtpTest(string targetEmail)
    {
        var spec = new ErrifyEmailTemplateSpec(
            Subject: "[Errify] Kiểm tra cấu hình SMTP gửi email",
            Preheader: "Email kiểm tra cấu hình SMTP từ Errify Admin Console.",
            RecipientDisplayName: targetEmail,
            Headline: "Kiểm tra cấu hình SMTP thành công",
            Paragraphs:
            [
                new ErrifyEmailParagraph(
                    [
                        new ErrifyEmailTextRun("Đây là email kiểm tra cấu hình SMTP từ "),
                        new ErrifyEmailTextRun("Errify Admin Console", IsBold: true),
                        new ErrifyEmailTextRun(".")
                    ]),
                new ErrifyEmailParagraph(
                    [
                        new ErrifyEmailTextRun("Nếu bạn nhận được email này, hệ thống đã sẵn sàng gửi email xác thực tài khoản, đặt lại mật khẩu và thông báo học tập.")
                    ])
            ]);

        return ErrifyEmailLayoutBuilder.Render(spec);
    }
}
