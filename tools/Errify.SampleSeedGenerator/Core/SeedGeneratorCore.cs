using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Application.SampleSeed;
using Errify.QuestionBank.Domain.Enums;

namespace Errify.SampleSeedGenerator.Core;

public interface IPatternRecipe
{
    string PatternCode { get; }

    IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level);
}

public sealed record GeneratedSeedDraft(
    string FrameId,
    string Content,
    string ExplanationVi,
    string CorrectAnswer,
    IReadOnlyList<string> Distractors);

public static class SeedGeneratorEngine
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    public static IReadOnlyList<SampleSeedQuestionItem> GenerateAll(IEnumerable<IPatternRecipe> recipes)
    {
        Dictionary<string, IPatternRecipe> recipeMap = recipes.ToDictionary(
            static r => r.PatternCode,
            StringComparer.Ordinal);

        var allItems = new List<SampleSeedQuestionItem>(SampleQuestionSeedCatalog.ExpectedTotalCount);

        foreach (string patternCode in SampleQuestionSeedCatalog.AllPatternCodes)
        {
            if (!recipeMap.TryGetValue(patternCode, out IPatternRecipe? recipe))
            {
                throw new InvalidOperationException($"Missing recipe for pattern '{patternCode}'.");
            }

            foreach (ContentLevel level in SampleQuestionSeedCatalog.AllLevels)
            {
                IReadOnlyList<GeneratedSeedDraft> drafts = recipe.BuildForLevel(level);
                if (drafts.Count < SampleQuestionSeedCatalog.QuestionsPerPatternPerLevel)
                {
                    throw new InvalidOperationException(
                        $"Recipe '{patternCode}' at level '{level}' produced only {drafts.Count} drafts (need >= {SampleQuestionSeedCatalog.QuestionsPerPatternPerLevel}).");
                }

                // Deterministically order drafts by FNV-1a hash of content to get balanced sampling if > 50,
                // or keep deterministic order and take exactly 50 unique contents.
                List<GeneratedSeedDraft> selected = drafts
                    .DistinctBy(static d => d.Content, StringComparer.OrdinalIgnoreCase)
                    .OrderBy(d => ComputeFnv1a64($"{patternCode}|{level}|{d.FrameId}|{d.Content}"))
                    .Take(SampleQuestionSeedCatalog.QuestionsPerPatternPerLevel)
                    .ToList();

                if (selected.Count != SampleQuestionSeedCatalog.QuestionsPerPatternPerLevel)
                {
                    throw new InvalidOperationException(
                        $"Recipe '{patternCode}' at level '{level}' produced only {selected.Count} unique drafts (need {SampleQuestionSeedCatalog.QuestionsPerPatternPerLevel}).");
                }

                int expectedOptions = SampleQuestionSeedCatalog.ExpectedOptionCount(level);

                for (int i = 0; i < selected.Count; i++)
                {
                    GeneratedSeedDraft draft = selected[i];
                    string externalKey = SampleQuestionSeedCatalog.BuildExternalKey(patternCode, level, i + 1);

                    List<AnswerOptionInput> options = BuildShuffledOptions(
                        externalKey,
                        draft.CorrectAnswer,
                        draft.Distractors,
                        expectedOptions);

                    allItems.Add(new SampleSeedQuestionItem(
                        externalKey,
                        draft.Content.Trim(),
                        level,
                        draft.ExplanationVi.Trim(),
                        options,
                        [patternCode],
                        draft.FrameId));
                }
            }
        }

        return allItems;
    }

    public static List<AnswerOptionInput> BuildShuffledOptions(
        string seedKey,
        string correct,
        IReadOnlyList<string> distractors,
        int expectedCount)
    {
        var list = new List<AnswerOptionInput>(expectedCount)
        {
            new(correct.Trim(), true)
        };

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { correct.Trim() };
        foreach (string distractor in distractors)
        {
            string trimmed = distractor.Trim();
            if (string.IsNullOrWhiteSpace(trimmed) || !seen.Add(trimmed))
            {
                continue;
            }

            list.Add(new AnswerOptionInput(trimmed, false));
            if (list.Count == expectedCount)
            {
                break;
            }
        }

        if (list.Count != expectedCount)
        {
            throw new InvalidOperationException(
                $"Seed '{seedKey}' has {list.Count} distinct options, expected {expectedCount}.");
        }

        // Deterministic Fisher-Yates shuffle using FNV-1a derived state
        ulong state = ComputeFnv1a64(seedKey + "|SHUFFLE");
        for (int i = list.Count - 1; i > 0; i--)
        {
            state = NextState(state);
            int j = (int)(state % (ulong)(i + 1));
            (list[i], list[j]) = (list[j], list[i]);
        }

        return list;
    }

    public static ulong ComputeFnv1a64(string text)
    {
        const ulong offsetBasis = 14695981039346656037UL;
        const ulong prime = 1099511628211UL;

        ulong hash = offsetBasis;
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        foreach (byte b in bytes)
        {
            hash ^= b;
            hash *= prime;
        }

        return hash;
    }

    private static ulong NextState(ulong x)
    {
        // SplitMix64 step (pure deterministic math, no System.Random)
        x += 0x9E3779B97F4A7C15UL;
        x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
        x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
        return x ^ (x >> 31);
    }

    public static void WritePerPatternJsonFiles(
        string outputDirectory,
        IReadOnlyList<SampleSeedQuestionItem> allItems)
    {
        Directory.CreateDirectory(outputDirectory);

        foreach (IGrouping<string, SampleSeedQuestionItem> group in allItems.GroupBy(static x => x.ErrorPatternCodes[0]))
        {
            string filePath = Path.Combine(outputDirectory, $"{group.Key}.json");
            string json = JsonSerializer.Serialize(group.ToList(), JsonOptions);
            File.WriteAllText(filePath, json + "\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
    }
}

public static class RecipeHelpers
{
    public static List<GeneratedSeedDraft> CrossProduct<TA, TB>(
        string framePrefix,
        IReadOnlyList<TA> first,
        IReadOnlyList<TB> second,
        Func<TA, TB, int, GeneratedSeedDraft> builder)
    {
        var results = new List<GeneratedSeedDraft>(first.Count * second.Count);
        for (int b = 0; b < second.Count; b++)
        {
            for (int a = 0; a < first.Count; a++)
            {
                results.Add(builder(first[a], second[b], b + 1));
            }
        }

        return results;
    }

    public static string Capitalize(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        return char.ToUpperInvariant(text[0]) + text[1..];
    }

    public static string LowerFirst(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        return char.ToLowerInvariant(text[0]) + text[1..];
    }
}
