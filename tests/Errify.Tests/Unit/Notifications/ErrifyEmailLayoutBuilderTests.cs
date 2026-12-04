using System.Net;
using Errify.Identity.Contracts;
using Errify.Notifications.Contracts.Email;
using Errify.Notifications.Domain.Enums;
using Errify.Notifications.Infrastructure.Email;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Errify.Tests.Unit.Notifications;

[Trait("Category", "Unit")]
public sealed class ErrifyEmailLayoutBuilderTests
{
    [Fact]
    public void Render_ShouldProduceResponsiveMomaStyleHtmlAndPlainTextFallback()
    {
        var spec = new ErrifyEmailTemplateSpec(
            Subject: "[Errify] Nhắc nhở giữ chuỗi Streak",
            Preheader: "Đừng để chuỗi 7 ngày học bị gián đoạn!",
            RecipientDisplayName: "Nguyễn Văn A",
            Headline: "Chuỗi ngày học sắp gián đoạn!",
            Paragraphs:
            [
                new ErrifyEmailParagraph(
                    [
                        new ErrifyEmailTextRun("Bạn đang có chuỗi "),
                        new ErrifyEmailTextRun("7 ngày liên tiếp", IsBold: true),
                        new ErrifyEmailTextRun(". Hãy hoàn thành 1 bài luyện tập hôm nay để giữ vững phong độ!")
                    ])
            ],
            HighlightCodeLabel: null,
            HighlightCodeValue: null,
            SecurityNoticeLabel: "Lưu ý:",
            SecurityNoticeText: "Chuỗi ngày học sẽ được đặt lại vào 23:59 UTC nếu chưa có lượt luyện tập.",
            CtaText: "Vào học ngay",
            CtaUrl: "https://errify.io.vn/practice?source=email&streak=7");

        ErrifyRenderedEmail rendered = ErrifyEmailLayoutBuilder.Render(spec);

        rendered.Subject.Should().Be("[Errify] Nhắc nhở giữ chuỗi Streak");

        rendered.HtmlBody.Should().Contain("<!DOCTYPE html>");
        rendered.HtmlBody.Should().Contain("#F4F5F7");
        rendered.HtmlBody.Should().Contain("#FFFFFF");
        rendered.HtmlBody.Should().Contain("border-radius:12px");
        rendered.HtmlBody.Should().Contain("#1D4ED8");
        rendered.HtmlBody.Should().Contain("Errify");
        rendered.HtmlBody.Should().Contain(WebUtility.HtmlEncode("Nguyễn Văn A"));
        rendered.HtmlBody.Should().Contain($"<strong>{WebUtility.HtmlEncode("7 ngày liên tiếp")}</strong>");
        rendered.HtmlBody.Should().Contain(WebUtility.HtmlEncode("Vào học ngay"));
        rendered.HtmlBody.Should().Contain("https://errify.io.vn/practice?source=email&amp;streak=7");
        rendered.HtmlBody.Should().Contain("Trân trọng");
        rendered.HtmlBody.Should().Contain(WebUtility.HtmlEncode("Đội ngũ Errify"));
        rendered.HtmlBody.Should().Contain("<hr");

        rendered.PlainTextBody.Should().Contain("Nguyễn Văn A");
        rendered.PlainTextBody.Should().Contain("7 ngày liên tiếp");
        rendered.PlainTextBody.Should().Contain("https://errify.io.vn/practice?source=email&streak=7");
        rendered.PlainTextBody.Should().Contain("Đội ngũ Errify");
    }

    [Fact]
    public void Render_ShouldHtmlEncodeAllDynamicInputsToPreventXss()
    {
        var spec = new ErrifyEmailTemplateSpec(
            Subject: "[Errify] <script>alert(1)</script>",
            Preheader: "<img src=x onerror=alert(1)>",
            RecipientDisplayName: "<script>alert('name')</script>",
            Headline: "Tiêu đề <b>giả mạo</b>",
            Paragraphs:
            [
                new ErrifyEmailParagraph(
                    [
                        new ErrifyEmailTextRun("<svg onload=alert(2)>", IsBold: true)
                    ])
            ],
            HighlightCodeLabel: "<script>label</script>",
            HighlightCodeValue: "<script>123456</script>",
            SecurityNoticeLabel: "<b>Cảnh báo</b>",
            SecurityNoticeText: "<script>alert('notice')</script>",
            CtaText: "<script>click</script>",
            CtaUrl: "https://errify.io.vn/verify?token=1&next=\"evil\"");

        ErrifyRenderedEmail rendered = ErrifyEmailLayoutBuilder.Render(spec);

        rendered.HtmlBody.Should().NotContain("<script>");
        rendered.HtmlBody.Should().NotContain("<img src=x");
        rendered.HtmlBody.Should().NotContain("<svg onload");
        rendered.HtmlBody.Should().Contain("&lt;script&gt;alert(&#39;name&#39;)&lt;/script&gt;");
        rendered.HtmlBody.Should().Contain("&lt;svg onload=alert(2)&gt;");
        rendered.HtmlBody.Should().Contain("&lt;script&gt;123456&lt;/script&gt;");
        rendered.HtmlBody.Should().Contain("&lt;script&gt;click&lt;/script&gt;");
        rendered.HtmlBody.Should().Contain("&quot;evil&quot;");
    }

    [Fact]
    public async Task SmtpEmailNotificationSender_WhenUserExists_ShouldRenderHtmlAndSendViaGateway()
    {
        IIdentityEmailGateway identityEmailGateway = Substitute.For<IIdentityEmailGateway>();
        Guid userId = Guid.NewGuid();
        identityEmailGateway
            .GetUserEmailContactAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new UserEmailContact(userId, "learner@errify.vn", "Minh"));

        IOptions<NotificationEmailOptions> options = Options.Create(new NotificationEmailOptions
        {
            WebBaseUrl = "https://errify.io.vn"
        });

        var sender = new SmtpEmailNotificationSender(
            identityEmailGateway,
            options,
            NullLogger<SmtpEmailNotificationSender>.Instance);

        await sender.SendNotificationEmailAsync(
            userId,
            "Lộ trình ôn tập hôm nay đã sẵn sàng",
            "Hệ thống đã chuẩn bị 10 câu hỏi ôn tập cá nhân hóa cho ngày 04/12/2026.",
            NotificationType.AdaptiveLearning,
            "/review",
            "Bắt đầu ôn tập ngay");

        await identityEmailGateway.Received(1).SendEmailAsync(
            "learner@errify.vn",
            "[Errify] Lộ trình ôn tập hôm nay đã sẵn sàng",
            Arg.Is<string>(html =>
                html.Contains("#F4F5F7") &&
                html.Contains("#1D4ED8") &&
                html.Contains("Minh") &&
                html.Contains(System.Net.WebUtility.HtmlEncode("Bắt đầu ôn tập ngay")) &&
                html.Contains("https://errify.io.vn/review")),
            Arg.Is<string>(plain =>
                plain.Contains("Minh") &&
                plain.Contains("https://errify.io.vn/review")),
            Arg.Any<CancellationToken>());
    }
}
