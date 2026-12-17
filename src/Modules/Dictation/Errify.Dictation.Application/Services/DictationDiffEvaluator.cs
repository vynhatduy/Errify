using System.Text.RegularExpressions;
using Errify.Dictation.Application.Models;

namespace Errify.Dictation.Application.Services;

public static partial class DictationDiffEvaluator
{
    public static DictationEvaluationResultDto Evaluate(
        Guid itemId,
        string correctTranscript,
        string submittedText)
    {
        string safeExpected = correctTranscript?.Trim() ?? string.Empty;
        string safeSubmitted = submittedText?.Trim() ?? string.Empty;

        List<WordToken> expectedWords = Tokenize(safeExpected);
        List<WordToken> submittedWords = Tokenize(safeSubmitted);

        List<(int ExpectedIdx, int SubmittedIdx)> anchors = ComputeLcsAnchors(expectedWords, submittedWords);

        List<DictationDiffTokenDto> submittedTokens = [];
        List<DictationDiffTokenDto> expectedTokens = [];

        int prevE = -1;
        int prevS = -1;
        int matchedCount = 0;

        foreach ((int nextE, int nextS) in anchors)
        {
            AppendGapTokens(
                expectedWords,
                submittedWords,
                prevE + 1,
                nextE,
                prevS + 1,
                nextS,
                submittedTokens,
                expectedTokens);

            WordToken exp = expectedWords[nextE];
            WordToken sub = submittedWords[nextS];
            submittedTokens.Add(new DictationDiffTokenDto(sub.Display, DictationDiffKind.Correct));
            expectedTokens.Add(new DictationDiffTokenDto(exp.Display, DictationDiffKind.Correct));
            matchedCount++;

            prevE = nextE;
            prevS = nextS;
        }

        AppendGapTokens(
            expectedWords,
            submittedWords,
            prevE + 1,
            expectedWords.Count,
            prevS + 1,
            submittedWords.Count,
            submittedTokens,
            expectedTokens);

        int denominator = Math.Max(expectedWords.Count, submittedWords.Count);
        int accuracyPercent = denominator == 0
            ? 0
            : (int)Math.Round(100.0 * matchedCount / denominator, MidpointRounding.AwayFromZero);

        bool isExactMatch = expectedWords.Count > 0 &&
                            matchedCount == expectedWords.Count &&
                            submittedWords.Count == expectedWords.Count;

        return new DictationEvaluationResultDto(
            itemId,
            safeSubmitted,
            safeExpected,
            accuracyPercent,
            matchedCount,
            expectedWords.Count,
            isExactMatch,
            submittedTokens,
            expectedTokens);
    }

    private static void AppendGapTokens(
        IReadOnlyList<WordToken> expectedWords,
        IReadOnlyList<WordToken> submittedWords,
        int expStart,
        int expEnd,
        int subStart,
        int subEnd,
        List<DictationDiffTokenDto> submittedTokens,
        List<DictationDiffTokenDto> expectedTokens)
    {
        int gapE = expEnd - expStart;
        int gapS = subEnd - subStart;
        int paired = Math.Min(gapE, gapS);

        for (int i = 0; i < paired; i++)
        {
            WordToken exp = expectedWords[expStart + i];
            WordToken sub = submittedWords[subStart + i];

            submittedTokens.Add(new DictationDiffTokenDto(sub.Display, DictationDiffKind.Wrong, exp.Display));
            expectedTokens.Add(new DictationDiffTokenDto(exp.Display, DictationDiffKind.Wrong));
        }

        for (int i = paired; i < gapS; i++)
        {
            WordToken extra = submittedWords[subStart + i];
            submittedTokens.Add(new DictationDiffTokenDto(extra.Display, DictationDiffKind.Extra));
        }

        for (int i = paired; i < gapE; i++)
        {
            WordToken missing = expectedWords[expStart + i];
            submittedTokens.Add(new DictationDiffTokenDto(missing.Display, DictationDiffKind.Missing, missing.Display));
            expectedTokens.Add(new DictationDiffTokenDto(missing.Display, DictationDiffKind.Missing));
        }
    }

    private static List<(int ExpectedIdx, int SubmittedIdx)> ComputeLcsAnchors(
        IReadOnlyList<WordToken> expected,
        IReadOnlyList<WordToken> submitted)
    {
        int n = expected.Count;
        int m = submitted.Count;
        int[,] dp = new int[n + 1, m + 1];

        for (int i = n - 1; i >= 0; i--)
        {
            for (int j = m - 1; j >= 0; j--)
            {
                if (string.Equals(expected[i].Normalized, submitted[j].Normalized, StringComparison.Ordinal))
                {
                    dp[i, j] = dp[i + 1, j + 1] + 1;
                }
                else
                {
                    dp[i, j] = Math.Max(dp[i + 1, j], dp[i, j + 1]);
                }
            }
        }

        List<(int ExpectedIdx, int SubmittedIdx)> anchors = [];
        int ei = 0;
        int sj = 0;

        while (ei < n && sj < m)
        {
            if (string.Equals(expected[ei].Normalized, submitted[sj].Normalized, StringComparison.Ordinal))
            {
                anchors.Add((ei, sj));
                ei++;
                sj++;
            }
            else if (dp[ei + 1, sj] >= dp[ei, sj + 1])
            {
                ei++;
            }
            else
            {
                sj++;
            }
        }

        return anchors;
    }

    private static List<WordToken> Tokenize(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        MatchCollection matches = WordRegex().Matches(text);
        List<EnglishNumberNormalizer.NormalizedToken> rawTokens = new(matches.Count);

        foreach (Match match in matches)
        {
            string display = match.Value;
            string normalized = NormalizeForCompare(display);
            if (normalized.Length == 0)
            {
                continue;
            }

            rawTokens.Add(new EnglishNumberNormalizer.NormalizedToken(display, normalized));
        }

        List<EnglishNumberNormalizer.NormalizedToken> normalizedTokens = EnglishNumberNormalizer.NormalizeTokens(rawTokens);
        return normalizedTokens.Select(t => new WordToken(t.Display, t.Normalized)).ToList();
    }

    private static string NormalizeForCompare(string token)
    {
        string normalized = token
            .Replace('\u2019', '\'')
            .Replace('\u2018', '\'')
            .Replace('\u201C', '"')
            .Replace('\u201D', '"')
            .Trim();

        // Trim surrounding punctuation so differences like "hello," vs "hello" don't mark the core word wrong.
        normalized = LeadingTrailingPunctuationRegex().Replace(normalized, string.Empty);
        return normalized.ToLowerInvariant();
    }

    [GeneratedRegex(@"\S+", RegexOptions.Compiled)]
    private static partial Regex WordRegex();

    [GeneratedRegex(@"^[\p{P}\p{S}]+|[\p{P}\p{S}]+$", RegexOptions.Compiled)]
    private static partial Regex LeadingTrailingPunctuationRegex();

    private readonly record struct WordToken(string Display, string Normalized);
}
