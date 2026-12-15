using System.Text.RegularExpressions;

namespace Errify.AIIntegration.Application.Audio;

public static partial class TtsTextSanitizer
{
    public static string SanitizeForSpeech(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        string withoutBlanks = BlankPlaceholderRegex().Replace(text, " ");
        string collapsedWhitespace = MultiWhitespaceRegex().Replace(withoutBlanks, " ").Trim();
        string cleanedPunctuation = SpaceBeforePunctuationRegex().Replace(collapsedWhitespace, "$1");

        return cleanedPunctuation.Trim();
    }

    [GeneratedRegex(@"[\[\(]\s*_{2,}\s*[\]\)]|_{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex BlankPlaceholderRegex();

    [GeneratedRegex(@"\s{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex MultiWhitespaceRegex();

    [GeneratedRegex(@"\s+([,.;:!?])", RegexOptions.CultureInvariant)]
    private static partial Regex SpaceBeforePunctuationRegex();
}
