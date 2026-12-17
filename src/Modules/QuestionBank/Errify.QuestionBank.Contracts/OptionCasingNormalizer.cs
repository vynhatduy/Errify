using System.Text.RegularExpressions;

namespace Errify.QuestionBank.Contracts;

/// <summary>
/// Normalizes capitalization of fill-in-the-blank answer options when the blank appears mid-sentence
/// (e.g. prevents "Is" from being capitalized in "The software ___ more efficient...").
/// </summary>
public static partial class OptionCasingNormalizer
{
    private static readonly HashSet<string> LowercaseMidSentenceWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "is", "are", "was", "were", "am", "be", "being", "been",
        "do", "does", "did", "done",
        "have", "has", "had", "having",
        "will", "would", "can", "could", "should", "shall", "may", "might", "must",
        "a", "an", "the",
        "in", "on", "at", "for", "since", "to", "of", "with", "by", "from", "into", "onto",
        "over", "under", "between", "among", "through", "during", "before", "after", "until",
        "about", "against", "without", "within", "as", "than", "then",
        "and", "or", "but", "so", "yet", "nor", "if", "unless", "although", "though", "because",
        "while", "when", "where", "however", "therefore", "moreover", "whether",
        "that", "which", "who", "whom", "whose", "this", "these", "those",
        "it", "its", "he", "him", "his", "she", "her", "hers", "they", "them", "their", "theirs",
        "we", "us", "our", "ours", "you", "your", "yours", "my", "mine", "me",
        "not", "no", "never", "always", "usually", "often", "sometimes", "rarely", "already", "just",
        "more", "most", "much", "many", "few", "little", "some", "any", "each", "every", "all",
        "both", "either", "neither", "several", "there", "here", "very", "too", "enough"
    };

    public static bool IsMidSentenceBlank(string? questionContent)
    {
        if (string.IsNullOrWhiteSpace(questionContent))
        {
            return false;
        }

        Match match = BlankRegex().Match(questionContent);
        if (!match.Success)
        {
            return false;
        }

        int idx = match.Index - 1;
        while (idx >= 0 && char.IsWhiteSpace(questionContent[idx]))
        {
            idx--;
        }

        if (idx < 0)
        {
            return false;
        }

        char prev = questionContent[idx];
        return prev is not ('.' or '!' or '?' or ':' or '\n' or '\r' or '"' or '\'' or '“' or '‘');
    }

    public static string NormalizeOptionText(string? questionContent, string optionText)
    {
        string trimmed = (optionText ?? string.Empty).Trim();
        if (trimmed.Length == 0 || !IsMidSentenceBlank(questionContent))
        {
            return trimmed;
        }

        if (!char.IsUpper(trimmed[0]))
        {
            return trimmed;
        }

        // Preserve pronoun "I" and its contractions ("I'm", "I've", "I'll", "I'd")
        if (trimmed.Equals("I", StringComparison.Ordinal) ||
            (trimmed.Length >= 2 && trimmed[0] == 'I' && trimmed[1] is '\'' or '\u2019' or ' '))
        {
            return trimmed;
        }

        // Preserve all-caps acronyms (e.g., "TV", "CEO", "USA")
        string firstWord = ExtractFirstWord(trimmed);
        if (firstWord.Length >= 2 && firstWord.All(char.IsUpper))
        {
            return trimmed;
        }

        if (!LowercaseMidSentenceWords.Contains(firstWord))
        {
            return trimmed;
        }

        return char.ToLowerInvariant(trimmed[0]) + trimmed[1..];
    }

    public static string NormalizeExplanation(string explanation, string originalOption, string normalizedOption)
    {
        if (string.IsNullOrWhiteSpace(explanation) ||
            string.Equals(originalOption, normalizedOption, StringComparison.Ordinal))
        {
            return explanation;
        }

        string updated = explanation
            .Replace($"'{originalOption}'", $"'{normalizedOption}'", StringComparison.Ordinal)
            .Replace($"\"{originalOption}\"", $"\"{normalizedOption}\"", StringComparison.Ordinal)
            .Replace($"`{originalOption}`", $"`{normalizedOption}`", StringComparison.Ordinal);

        return updated;
    }

    private static string ExtractFirstWord(string text)
    {
        int i = 0;
        while (i < text.Length && (char.IsLetter(text[i]) || text[i] is '\'' or '\u2019'))
        {
            i++;
        }

        return i == 0 ? string.Empty : text[..i];
    }

    [GeneratedRegex(@"_{2,}", RegexOptions.Compiled)]
    private static partial Regex BlankRegex();
}
