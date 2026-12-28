using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Errify.Web.Services.Markdown;

/// <summary>
/// Safely renders Vietnamese error explanations with semantic highlights for key grammar formulas,
/// quoted English terms, explicit emphasis (**...**, ==...==, `...`), and correctness cues.
/// All input text is HTML-encoded before markup tokens are applied to guarantee XSS safety.
/// </summary>
public static partial class ExplanationHighlightRenderer
{
    public static string ToHighlightedHtml(string? explanationText)
    {
        if (string.IsNullOrWhiteSpace(explanationText))
        {
            return string.Empty;
        }

        // Preserve placeholders so nested patterns never corrupt already-highlighted HTML tags.
        List<string> tokens = [];

        // Escape the 5 HTML-significant characters for strict XSS safety while preserving Vietnamese UTF-8 characters.
        string working = EscapeHtmlChars(explanationText.Trim());

        string StoreToken(string html)
        {
            int index = tokens.Count;
            tokens.Add(html);
            return $"\u0001HL{index}\u0002";
        }

        // 1. Explicit emphasis markers: ==...==, **...**, `...`
        working = ExplicitHighlightRegex().Replace(working, m =>
        {
            string inner = m.Groups["inner"].Value;
            return StoreToken($"<mark class=\"hl-key\">{inner}</mark>");
        });

        // 2. Quoted English phrases or key examples: "..." or '...' (encoded as &quot; and &#39;)
        working = DoubleQuotedTermRegex().Replace(working, m =>
        {
            string inner = m.Groups["inner"].Value;
            return StoreToken($"<mark class=\"hl-term\">&ldquo;{inner}&rdquo;</mark>");
        });

        working = SingleQuotedTermRegex().Replace(working, m =>
        {
            string prefix = m.Groups["prefix"].Value;
            string inner = m.Groups["inner"].Value;
            return $"{prefix}{StoreToken($"<mark class=\"hl-term\">&lsquo;{inner}&rsquo;</mark>")}";
        });

        // 3. Common grammar formulas (e.g. have/has + V3, be + V3/ed, V-ing, to + V, S + V, a/an/the, in/on/at, for/since)
        working = GrammarFormulaRegex().Replace(working, m =>
            StoreToken($"<mark class=\"hl-formula\">{m.Value}</mark>"));

        // 4. Semantic labels & guidance keywords (Avoid / Correct / Rule)
        working = AvoidKeywordRegex().Replace(working, m =>
            StoreToken($"<span class=\"hl-avoid\">{m.Value}</span>"));

        working = CorrectKeywordRegex().Replace(working, m =>
            StoreToken($"<span class=\"hl-correct\">{m.Value}</span>"));

        working = RuleLabelRegex().Replace(working, m =>
            StoreToken($"<span class=\"hl-rule\">{m.Value}</span>"));

        // 5. Restore placeholders and convert line breaks to <br />
        StringBuilder output = new(working.Length + tokens.Count * 24);
        int cursor = 0;
        foreach (Match match in PlaceholderRegex().Matches(working))
        {
            if (match.Index > cursor)
            {
                output.Append(working, cursor, match.Index - cursor);
            }

            if (int.TryParse(match.Groups[1].Value, out int tokenIndex) &&
                tokenIndex >= 0 &&
                tokenIndex < tokens.Count)
            {
                bool needsLeadingSpace =
                    match.Index > 0 &&
                    output.Length > 0 &&
                    !char.IsWhiteSpace(output[^1]) &&
                    (char.IsLetterOrDigit(working[match.Index - 1]) || working[match.Index - 1] == '\u0002');

                if (needsLeadingSpace)
                {
                    output.Append(' ');
                }

                output.Append(tokens[tokenIndex]);

                int afterIndex = match.Index + match.Length;
                if (afterIndex < working.Length && char.IsLetterOrDigit(working[afterIndex]))
                {
                    output.Append(' ');
                }
            }
            else
            {
                output.Append(match.Value);
            }
            cursor = match.Index + match.Length;
        }

        if (cursor < working.Length)
        {
            output.Append(working, cursor, working.Length - cursor);
        }

        return output.ToString()
            .Replace("\r\n", "<br />", StringComparison.Ordinal)
            .Replace("\n", "<br />", StringComparison.Ordinal);
    }

    private static string EscapeHtmlChars(string text)
    {
        return text
            .Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal)
            .Replace("'", "&#39;", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"(?:==(?<inner>[^=\r\n]{1,120})==|\*\*(?<inner>[^*\r\n]{1,120})\*\*|`(?<inner>[^`\r\n]{1,120})`)", RegexOptions.Compiled)]
    private static partial Regex ExplicitHighlightRegex();

    [GeneratedRegex(@"&quot;(?<inner>[^&]{1,80}?)&quot;", RegexOptions.Compiled)]
    private static partial Regex DoubleQuotedTermRegex();

    // Match single-quoted terms only when preceded by start/whitespace/open punctuation to avoid English contractions like don't / it's.
    [GeneratedRegex(@"(?<prefix>^|[\s(\[:,;—–-])&#39;(?<inner>[^&\r\n]{1,60}?)&#39;(?=$|[\s)\]\.,;:!?—–-])", RegexOptions.Compiled)]
    private static partial Regex SingleQuotedTermRegex();

    [GeneratedRegex(
        @"\b(?:have/has\s*\+\s*V3(?:/ed)?|has/have\s*\+\s*V3(?:/ed)?|had\s*\+\s*V3(?:/ed)?|be\s*\+\s*V3(?:/ed)?|to\s*\+\s*V1?|S\s*\+\s*V(?:2|3|-ed|-ing|-s/es)?|V-ing|V-ed|V-s/es|V3/ed|V2/ed|to-V|V[123]|a/an/the|in/on/at|for/since)\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase)]
    private static partial Regex GrammarFormulaRegex();

    [GeneratedRegex(
        @"(?<!\p{L})(?:Sai:|Lỗi:|Không dùng|Không sử dụng|Tránh dùng|Thay vì)(?!\p{L})",
        RegexOptions.Compiled | RegexOptions.IgnoreCase)]
    private static partial Regex AvoidKeywordRegex();

    [GeneratedRegex(
        @"(?<!\p{L})(?:Đúng:|Phải dùng|Nên dùng|Cần dùng|Đáp án đúng)(?!\p{L})",
        RegexOptions.Compiled | RegexOptions.IgnoreCase)]
    private static partial Regex CorrectKeywordRegex();

    [GeneratedRegex(
        @"(?<!\p{L})(?:Công thức:|Quy tắc:|Lưu ý:|Mẹo:|Cấu trúc:)(?!\p{L})",
        RegexOptions.Compiled | RegexOptions.IgnoreCase)]
    private static partial Regex RuleLabelRegex();

    [GeneratedRegex("\u0001HL(\\d+)\u0002", RegexOptions.Compiled)]
    private static partial Regex PlaceholderRegex();
}
