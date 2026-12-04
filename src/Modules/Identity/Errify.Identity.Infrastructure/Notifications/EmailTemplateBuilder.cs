using System.Net;

namespace Errify.Identity.Infrastructure.Notifications;

public static class EmailTemplateBuilder
{
    public static string BuildOtpVerificationHtml(string email, string verificationToken)
    {
        string safeEmail = WebUtility.HtmlEncode(email);
        string safeOtp = WebUtility.HtmlEncode(verificationToken);

        string bodyContent =
            $"""
            <p style="margin:0 0 16px;font-size:15px;line-height:1.6;color:#334155;">
              Xin chào <strong>{safeEmail}</strong>,
            </p>
            <p style="margin:0 0 20px;font-size:15px;line-height:1.6;color:#334155;">
              Cảm ơn bạn đã đăng ký tài khoản tại <strong>Errify</strong>. Vui lòng sử dụng mã OTP 6 chữ số bên dưới để hoàn tất xác thực email của bạn:
            </p>
            <table role="presentation" width="100%" cellspacing="0" cellpadding="0" border="0" style="margin:0 0 22px;">
              <tr>
                <td align="center" style="background-color:#eef2ff;border:1px dashed #818cf8;border-radius:12px;padding:20px 16px;">
                  <div style="font-size:11px;font-weight:700;letter-spacing:1.4px;text-transform:uppercase;color:#4f46e5;margin-bottom:8px;">
                    Mã xác thực OTP
                  </div>
                  <div style="font-family:'SFMono-Regular',Consolas,'Liberation Mono',Menlo,monospace;font-size:34px;font-weight:800;letter-spacing:8px;color:#1e1b4b;line-height:1.2;">
                    {safeOtp}
                  </div>
                </td>
              </tr>
            </table>
            <table role="presentation" width="100%" cellspacing="0" cellpadding="0" border="0" style="margin:0 0 18px;">
              <tr>
                <td style="background-color:#f8fafc;border-left:4px solid #4f46e5;border-radius:6px;padding:12px 14px;font-size:13px;line-height:1.55;color:#475569;">
                  <strong style="color:#1e293b;">Thời hạn hiệu lực:</strong> Mã OTP có hiệu lực trong <strong>15 phút</strong>. Tuyệt đối không chia sẻ mã này cho bất kỳ ai.
                </td>
              </tr>
            </table>
            <p style="margin:0;font-size:13px;line-height:1.6;color:#64748b;">
              Nếu bạn không thực hiện đăng ký tài khoản Errify, bạn có thể bỏ qua email này một cách an toàn.
            </p>
            """;

        return WrapLayout(
            preheader: $"Mã OTP xác thực Errify của bạn là {verificationToken} (hiệu lực 15 phút).",
            badge: "XÁC THỰC TÀI KHOẢN",
            title: "Xác thực địa chỉ email",
            bodyContent: bodyContent);
    }

    public static string BuildPasswordResetHtml(string email, string resetUrl)
    {
        string safeEmail = WebUtility.HtmlEncode(email);
        string safeUrl = WebUtility.HtmlEncode(resetUrl);

        string bodyContent =
            $"""
            <p style="margin:0 0 16px;font-size:15px;line-height:1.6;color:#334155;">
              Xin chào <strong>{safeEmail}</strong>,
            </p>
            <p style="margin:0 0 22px;font-size:15px;line-height:1.6;color:#334155;">
              Chúng tôi vừa nhận được yêu cầu đặt lại mật khẩu cho tài khoản <strong>Errify</strong> của bạn. Nhấn vào nút bên dưới để thiết lập mật khẩu mới:
            </p>
            <table role="presentation" width="100%" cellspacing="0" cellpadding="0" border="0" style="margin:0 0 24px;">
              <tr>
                <td align="center">
                  <a href="{safeUrl}"
                     target="_blank"
                     rel="noopener noreferrer"
                     style="display:inline-block;background-color:#4f46e5;color:#ffffff;font-size:15px;font-weight:700;text-decoration:none;padding:14px 28px;border-radius:10px;box-shadow:0 4px 12px rgba(79,70,229,0.28);">
                    Đặt lại mật khẩu ngay
                  </a>
                </td>
              </tr>
            </table>
            <table role="presentation" width="100%" cellspacing="0" cellpadding="0" border="0" style="margin:0 0 20px;">
              <tr>
                <td style="background-color:#fffbeb;border:1px solid #fde68a;border-left:4px solid #f59e0b;border-radius:8px;padding:12px 14px;font-size:13px;line-height:1.55;color:#92400e;">
                  <strong>Lưu ý quan trọng:</strong> Liên kết này chỉ có hiệu lực trong <strong>5 phút</strong> và chỉ sử dụng được <strong>1 lần duy nhất</strong>.
                </td>
              </tr>
            </table>
            <p style="margin:0 0 8px;font-size:13px;font-weight:600;color:#475569;">
              Nếu nút không hoạt động, hãy sao chép đường dẫn sau vào trình duyệt:
            </p>
            <div style="background-color:#f1f5f9;border:1px solid #e2e8f0;border-radius:8px;padding:10px 12px;margin:0 0 18px;word-break:break-all;font-family:'SFMono-Regular',Consolas,monospace;font-size:12px;line-height:1.5;color:#4f46e5;">
              <a href="{safeUrl}" target="_blank" rel="noopener noreferrer" style="color:#4f46e5;text-decoration:none;">{safeUrl}</a>
            </div>
            <p style="margin:0;font-size:13px;line-height:1.6;color:#64748b;">
              Nếu bạn không yêu cầu đặt lại mật khẩu, vui lòng bỏ qua email này — mật khẩu hiện tại của bạn vẫn được giữ nguyên an toàn.
            </p>
            """;

        return WrapLayout(
            preheader: "Yêu cầu đặt lại mật khẩu Errify — liên kết có hiệu lực trong 5 phút.",
            badge: "KHÔI PHỤC MẬT KHẨU",
            title: "Đặt lại mật khẩu của bạn",
            bodyContent: bodyContent);
    }

    private static string WrapLayout(
        string preheader,
        string badge,
        string title,
        string bodyContent)
    {
        string safePreheader = WebUtility.HtmlEncode(preheader);
        string safeBadge = WebUtility.HtmlEncode(badge);
        string safeTitle = WebUtility.HtmlEncode(title);

        return
            $"""
            <!DOCTYPE html>
            <html lang="vi">
            <head>
              <meta charset="utf-8" />
              <meta name="viewport" content="width=device-width, initial-scale=1.0" />
              <title>{safeTitle} — Errify</title>
            </head>
            <body style="margin:0;padding:0;background-color:#f1f5f9;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Helvetica,Arial,sans-serif;-webkit-font-smoothing:antialiased;">
              <div style="display:none;max-height:0;overflow:hidden;opacity:0;color:transparent;">
                {safePreheader}
              </div>
              <table role="presentation" width="100%" cellspacing="0" cellpadding="0" border="0" style="background-color:#f1f5f9;padding:32px 16px;">
                <tr>
                  <td align="center">
                    <table role="presentation" width="100%" cellspacing="0" cellpadding="0" border="0" style="max-width:560px;background-color:#ffffff;border-radius:16px;overflow:hidden;border:1px solid #e2e8f0;box-shadow:0 8px 24px rgba(15,23,42,0.06);">
                      <tr>
                        <td style="background:linear-gradient(135deg,#4338ca 0%,#6366f1 100%);background-color:#4f46e5;padding:28px 32px;text-align:left;">
                          <div style="display:inline-block;background-color:rgba(255,255,255,0.18);color:#e0e7ff;font-size:11px;font-weight:700;letter-spacing:1.2px;padding:4px 10px;border-radius:999px;margin-bottom:12px;">
                            {safeBadge}
                          </div>
                          <h1 style="margin:0;font-size:22px;font-weight:800;line-height:1.3;color:#ffffff;">
                            {safeTitle}
                          </h1>
                        </td>
                      </tr>
                      <tr>
                        <td style="padding:28px 32px;">
                          {bodyContent}
                        </td>
                      </tr>
                      <tr>
                        <td style="background-color:#f8fafc;border-top:1px solid #e2e8f0;padding:18px 32px;text-align:center;">
                          <p style="margin:0 0 4px;font-size:12px;font-weight:700;color:#475569;">
                            Errify — Nền tảng luyện tập &amp; khắc phục lỗi sai thông minh
                          </p>
                          <p style="margin:0;font-size:11px;color:#94a3b8;">
                            Email tự động từ hệ thống Errify. Vui lòng không trả lời email này.
                          </p>
                        </td>
                      </tr>
                    </table>
                  </td>
                </tr>
              </table>
            </body>
            </html>
            """;
    }
}
