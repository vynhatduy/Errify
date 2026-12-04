using System.Net;
using System.Text;

namespace Errify.Notifications.Contracts.Email;

public sealed record ErrifyEmailTextRun(string Text, bool IsBold = false);

public sealed record ErrifyEmailParagraph(IReadOnlyList<ErrifyEmailTextRun> Runs);

public sealed record ErrifyEmailTemplateSpec(
    string Subject,
    string Preheader,
    string RecipientDisplayName,
    string Headline,
    IReadOnlyList<ErrifyEmailParagraph> Paragraphs,
    string? HighlightCodeLabel = null,
    string? HighlightCodeValue = null,
    string? SecurityNoticeLabel = null,
    string? SecurityNoticeText = null,
    string? CtaText = null,
    string? CtaUrl = null,
    string? ClosingNote = null);

public sealed record ErrifyRenderedEmail(
    string Subject,
    string HtmlBody,
    string PlainTextBody);

public static class ErrifyEmailLayoutBuilder
{
    public static ErrifyRenderedEmail Render(ErrifyEmailTemplateSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        string safePreheader = Encode(spec.Preheader);
        string safeRecipient = Encode(spec.RecipientDisplayName);
        string safeHeadline = Encode(spec.Headline);

        var htmlBodyBuilder = new StringBuilder();
        var plainBuilder = new StringBuilder();

        plainBuilder.AppendLine(spec.Headline);
        plainBuilder.AppendLine();
        plainBuilder.AppendLine($"Xin chào {spec.RecipientDisplayName},");
        plainBuilder.AppendLine();

        htmlBodyBuilder.AppendLine(
            $"""
            <p style="margin:0 0 16px;font-size:15px;line-height:1.65;color:#1F2937;">
              Xin chào <strong>{safeRecipient}</strong>,
            </p>
            """);

        foreach (ErrifyEmailParagraph paragraph in spec.Paragraphs)
        {
            htmlBodyBuilder.Append("<p style=\"margin:0 0 16px;font-size:15px;line-height:1.65;color:#374151;\">");
            foreach (ErrifyEmailTextRun run in paragraph.Runs)
            {
                string encoded = Encode(run.Text);
                if (run.IsBold)
                {
                    htmlBodyBuilder.Append($"<strong>{encoded}</strong>");
                }
                else
                {
                    htmlBodyBuilder.Append(encoded);
                }

                plainBuilder.Append(run.Text);
            }

            htmlBodyBuilder.AppendLine("</p>");
            plainBuilder.AppendLine();
            plainBuilder.AppendLine();
        }

        if (!string.IsNullOrWhiteSpace(spec.HighlightCodeValue))
        {
            string safeCodeLabel = Encode(spec.HighlightCodeLabel ?? "Mã xác thực");
            string safeCodeValue = Encode(spec.HighlightCodeValue);

            htmlBodyBuilder.AppendLine(
                $"""
                <table role="presentation" width="100%" cellspacing="0" cellpadding="0" border="0" style="margin:20px 0 22px;">
                  <tr>
                    <td align="center" style="background-color:#EFF6FF;border:1px dashed #93C5FD;border-radius:10px;padding:18px 16px;">
                      <div style="font-size:11px;font-weight:700;letter-spacing:1.3px;text-transform:uppercase;color:#1D4ED8;margin-bottom:8px;">
                        {safeCodeLabel}
                      </div>
                      <div style="font-family:'SFMono-Regular',Consolas,'Liberation Mono',Menlo,monospace;font-size:32px;font-weight:800;letter-spacing:8px;color:#1E3A8A;line-height:1.2;">
                        {safeCodeValue}
                      </div>
                    </td>
                  </tr>
                </table>
                """);

            plainBuilder.AppendLine($"{spec.HighlightCodeLabel ?? "Mã xác thực"}: {spec.HighlightCodeValue}");
            plainBuilder.AppendLine();
        }

        if (!string.IsNullOrWhiteSpace(spec.CtaText) && !string.IsNullOrWhiteSpace(spec.CtaUrl))
        {
            string safeCtaText = Encode(spec.CtaText);
            string safeCtaUrl = Encode(spec.CtaUrl);

            htmlBodyBuilder.AppendLine(
                $"""
                <table role="presentation" width="100%" cellspacing="0" cellpadding="0" border="0" style="margin:22px 0 24px;">
                  <tr>
                    <td align="center">
                      <a href="{safeCtaUrl}"
                         target="_blank"
                         rel="noopener noreferrer"
                         style="display:inline-block;background-color:#1D4ED8;color:#FFFFFF;font-size:15px;font-weight:700;text-decoration:none;padding:13px 28px;border-radius:8px;">
                        {safeCtaText}
                      </a>
                    </td>
                  </tr>
                </table>
                """);

            plainBuilder.AppendLine($"{spec.CtaText}: {spec.CtaUrl}");
            plainBuilder.AppendLine();
        }

        if (!string.IsNullOrWhiteSpace(spec.SecurityNoticeText))
        {
            string safeNoticeLabel = Encode(spec.SecurityNoticeLabel ?? "Lưu ý quan trọng:");
            string safeNoticeText = Encode(spec.SecurityNoticeText);

            htmlBodyBuilder.AppendLine(
                $"""
                <table role="presentation" width="100%" cellspacing="0" cellpadding="0" border="0" style="margin:0 0 20px;">
                  <tr>
                    <td style="background-color:#FFFBEB;border:1px solid #FDE68A;border-left:4px solid #D97706;border-radius:8px;padding:12px 14px;font-size:13px;line-height:1.6;color:#92400E;">
                      <strong>{safeNoticeLabel}</strong> {safeNoticeText}
                    </td>
                  </tr>
                </table>
                """);

            plainBuilder.AppendLine($"{spec.SecurityNoticeLabel ?? "Lưu ý quan trọng:"} {spec.SecurityNoticeText}");
            plainBuilder.AppendLine();
        }

        if (!string.IsNullOrWhiteSpace(spec.ClosingNote))
        {
            string safeClosing = Encode(spec.ClosingNote);
            htmlBodyBuilder.AppendLine(
                $"""
                <p style="margin:0 0 20px;font-size:13px;line-height:1.6;color:#6B7280;">
                  {safeClosing}
                </p>
                """);

            plainBuilder.AppendLine(spec.ClosingNote);
            plainBuilder.AppendLine();
        }

        htmlBodyBuilder.AppendLine(
            """
            <p style="margin:0 0 4px;font-size:14px;line-height:1.6;color:#374151;">
              Trân trọng,<br/>
              <strong>Đội ngũ Errify</strong>
            </p>
            """);

        plainBuilder.AppendLine("Trân trọng,");
        plainBuilder.AppendLine("Đội ngũ Errify");

        if (!string.IsNullOrWhiteSpace(spec.CtaUrl))
        {
            string safeCtaUrl = Encode(spec.CtaUrl);
            htmlBodyBuilder.AppendLine(
                $"""
                <hr style="border:none;border-top:1px solid #E5E7EB;margin:24px 0 18px;" />
                <p style="margin:0 0 8px;font-size:12px;line-height:1.5;color:#6B7280;">
                  Nếu nút trên không hoạt động, vui lòng sao chép và dán đường dẫn sau vào trình duyệt của bạn:
                </p>
                <p style="margin:0;word-break:break-all;font-family:'SFMono-Regular',Consolas,monospace;font-size:12px;line-height:1.5;color:#1D4ED8;">
                  <a href="{safeCtaUrl}" target="_blank" rel="noopener noreferrer" style="color:#1D4ED8;text-decoration:underline;">{safeCtaUrl}</a>
                </p>
                """);
        }

        string html =
            $"""
            <!DOCTYPE html>
            <html lang="vi">
            <head>
              <meta charset="utf-8" />
              <meta name="viewport" content="width=device-width, initial-scale=1.0" />
              <title>{safeHeadline} — Errify</title>
            </head>
            <body style="margin:0;padding:0;background-color:#F4F5F7;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Helvetica,Arial,sans-serif;-webkit-font-smoothing:antialiased;">
              <div style="display:none;max-height:0;overflow:hidden;opacity:0;color:transparent;">
                {safePreheader}
              </div>
              <table role="presentation" width="100%" cellspacing="0" cellpadding="0" border="0" style="background-color:#F4F5F7;padding:36px 16px;">
                <tr>
                  <td align="center">
                    <table role="presentation" width="100%" cellspacing="0" cellpadding="0" border="0" style="max-width:560px;background-color:#FFFFFF;border-radius:12px;overflow:hidden;border:1px solid #E5E7EB;box-shadow:0 4px 16px rgba(15,23,42,0.06);">
                      <tr>
                        <td align="center" style="padding:28px 32px 18px;border-bottom:1px solid #F3F4F6;">
                          <div style="font-size:26px;font-weight:800;letter-spacing:-0.4px;color:#1D4ED8;line-height:1.2;">
                            Errify
                          </div>
                          <h1 style="margin:12px 0 0;font-size:20px;font-weight:700;line-height:1.35;color:#111827;">
                            {safeHeadline}
                          </h1>
                        </td>
                      </tr>
                      <tr>
                        <td style="padding:26px 32px 30px;">
                          {htmlBodyBuilder}
                        </td>
                      </tr>
                    </table>
                    <table role="presentation" width="100%" cellspacing="0" cellpadding="0" border="0" style="max-width:560px;margin-top:16px;">
                      <tr>
                        <td align="center" style="font-size:11px;line-height:1.5;color:#9CA3AF;">
                          Email tự động từ hệ thống Errify. Vui lòng không trả lời email này.
                        </td>
                      </tr>
                    </table>
                  </td>
                </tr>
              </table>
            </body>
            </html>
            """;

        return new ErrifyRenderedEmail(
            spec.Subject,
            html,
            plainBuilder.ToString().TrimEnd());
    }

    private static string Encode(string? value)
        => WebUtility.HtmlEncode(value ?? string.Empty);
}
