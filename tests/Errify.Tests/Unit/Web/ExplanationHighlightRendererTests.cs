using Errify.Web.Services.Markdown;
using FluentAssertions;

namespace Errify.Tests.Unit.Web;

[Trait("Category", "Unit")]
public sealed class ExplanationHighlightRendererTests
{
    [Fact]
    public void ToHighlightedHtml_HighlightsFormulasQuotedTermsAndSemanticLabels()
    {
        string input = "Lưu ý: Không dùng 'have visited' với 'yesterday'. Phải dùng V2/ed thay vì have/has + V3. **Quy tắc quan trọng**.";

        string html = ExplanationHighlightRenderer.ToHighlightedHtml(input);

        html.Should().Contain("<span class=\"hl-rule\">Lưu ý:</span>");
        html.Should().Contain("<span class=\"hl-avoid\">Không dùng</span>");
        html.Should().Contain("<mark class=\"hl-term\">&lsquo;have visited&rsquo;</mark>");
        html.Should().Contain("<mark class=\"hl-term\">&lsquo;yesterday&rsquo;</mark>");
        html.Should().Contain("<span class=\"hl-correct\">Phải dùng</span>");
        html.Should().Contain("<mark class=\"hl-formula\">V2/ed</mark>");
        html.Should().Contain("<mark class=\"hl-formula\">have/has + V3</mark>");
        html.Should().Contain("<mark class=\"hl-key\">Quy tắc quan trọng</mark>");
    }

    [Fact]
    public void ToHighlightedHtml_DoesNotCorruptEnglishContractions()
    {
        string input = "Câu phủ định don't và it's không bị cắt sai dấu nháy đơn.";

        string html = ExplanationHighlightRenderer.ToHighlightedHtml(input);

        html.Should().NotContain("<mark class=\"hl-term\">");
        html.Should().Contain("don&#39;t");
        html.Should().Contain("it&#39;s");
    }

    [Fact]
    public void ToHighlightedHtml_EscapesRawHtmlForXssSafety()
    {
        string input = "Không dùng <script>alert('xss')</script> trong câu.";

        string html = ExplanationHighlightRenderer.ToHighlightedHtml(input);

        html.Should().NotContain("<script>");
        html.Should().Contain("&lt;script&gt;");
    }

    [Fact]
    public void ToHighlightedHtml_PreservesAndEnsuresSingleSpaceAroundHighlightedTerms()
    {
        string normal = ExplanationHighlightRenderer.ToHighlightedHtml(
            "Vì vậy đáp án đúng là 'resolves', nên phải dùng 'a' thay vì giữ nguyên 'an'.");

        normal.Should().Contain("Vì vậy <span class=\"hl-correct\">đáp án đúng</span> là <mark class=\"hl-term\">&lsquo;resolves&rsquo;</mark>");
        normal.Should().Contain("nên <span class=\"hl-correct\">phải dùng</span> <mark class=\"hl-term\">&lsquo;a&rsquo;</mark>");
        normal.Should().Contain("<span class=\"hl-avoid\">thay vì</span> giữ nguyên <mark class=\"hl-term\">&lsquo;an&rsquo;</mark>.");

        string glued = ExplanationHighlightRenderer.ToHighlightedHtml("nên**phải dùng**a");
        glued.Should().Contain("nên <mark class=\"hl-key\">phải dùng</mark> a");
    }
}
