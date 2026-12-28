using System.Globalization;
using System.Text.RegularExpressions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Domain.ValueObjects;
using Errify.SharedKernel.Exceptions;

namespace Errify.QuestionBank.Application.SampleSeed;

public static partial class SampleQuestionSeedValidator
{
    private static readonly DateTimeOffset FixedValidationInstant =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly HashSet<string> VowelSoundExceptionsStartingWithConsonant = new(StringComparer.OrdinalIgnoreCase)
    {
        "hour", "hours", "hourly", "honest", "honestly", "honor", "honour", "honorable", "honourable",
        "heir", "heiress", "herb", "mba", "mp3", "mri", "ngo", "x-ray", "sms", "html", "fbi", "hr",
        "phd", "sql", "llm", "rn", "rsvp", "sla", "esg", "it"
    };

    private static readonly HashSet<string> ConsonantSoundExceptionsStartingWithVowel = new(StringComparer.OrdinalIgnoreCase)
    {
        "university", "universities", "uniform", "uniforms", "unique", "unit", "units", "union", "unions", "united",
        "useful", "user", "users", "usual", "utensil", "utility", "utilities", "european", "euro", "euros",
        "euphemism", "eulogy", "one", "one-way", "one-time", "once", "ubiquitous", "unanimous", "unilateral",
        "universal", "uranium", "usage"
    };

    private static readonly HashSet<string> IrregularPastForms = new(StringComparer.OrdinalIgnoreCase)
    {
        "went", "came", "saw", "took", "gave", "made", "wrote", "spoke", "broke", "chose",
        "drove", "ate", "fell", "felt", "found", "flew", "forgot", "got", "grew", "had",
        "heard", "held", "kept", "knew", "left", "lost", "met", "paid", "put", "read",
        "ran", "said", "sent", "sat", "slept", "spent", "stood", "swam", "taught", "told",
        "thought", "understood", "wore", "won", "began", "brought", "built", "bought", "caught",
        "drew", "drank", "fought", "forgave", "froze", "hidden", "hid", "led", "lent", "lit",
        "meant", "rode", "rang", "rose", "sold", "shook", "shone", "shot", "showed", "sang",
        "sank", "stole", "struck", "swore", "swept", "threw", "woke", "withdrew", "withstood",
        "underwent", "undertook", "upheld", "overcame", "foresaw", "forbade", "begun", "broken",
        "chosen", "driven", "eaten", "fallen", "flown", "forgotten", "frozen", "given", "gone",
        "grown", "known", "ridden", "risen", "seen", "shaken", "shown", "spoken", "stolen",
        "sworn", "taken", "thrown", "woken", "worn", "written", "withdrawn", "undertaken",
        "overcome", "foreseen", "forbidden", "proven", "borne", "beaten", "bitten", "blown"
    };

    private static readonly HashSet<string> RelativeMarkers = new(StringComparer.OrdinalIgnoreCase)
    {
        "who", "whom", "which", "whose", "that", "where", "when", "why",
        "in which", "on which", "at which", "for which", "to which", "by which", "with which", "from which", "of which"
    };

    private static readonly HashSet<string> TimePrepositions = new(StringComparer.OrdinalIgnoreCase)
    {
        "in", "on", "at"
    };

    private static readonly HashSet<string> PlacePrepositions = new(StringComparer.OrdinalIgnoreCase)
    {
        "in", "on", "at"
    };

    public static SampleSeedValidationReport Validate(
        IReadOnlyList<SampleSeedQuestionItem> items,
        bool requireCompleteCatalog = true)
    {
        ArgumentNullException.ThrowIfNull(items);

        var issues = new List<SampleSeedValidationIssue>();
        var seenKeys = new HashSet<string>(StringComparer.Ordinal);
        var seenContents = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var bucketCounts = new Dictionary<(string Pattern, ContentLevel Level), int>();

        foreach (SampleSeedQuestionItem item in items)
        {
            string key = item.ExternalKey ?? string.Empty;

            // G2: ExternalKey format & uniqueness
            if (!ExternalKeyRegex().IsMatch(key))
            {
                issues.Add(new(key, "G2", $"ExternalKey '{key}' does not match SEED-V1-{{PATTERN}}-{{LEVEL}}-{{NNN}}."));
            }
            else if (!seenKeys.Add(key))
            {
                issues.Add(new(key, "G2", $"Duplicate ExternalKey '{key}'."));
            }

            // G3: Pattern belongs to catalog and matches key
            if (item.ErrorPatternCodes is null || item.ErrorPatternCodes.Count != 1)
            {
                issues.Add(new(key, "G3", "Sample seed question must have exactly 1 ErrorPatternCode."));
            }
            else
            {
                string patternCode = item.ErrorPatternCodes[0];
                if (!SampleQuestionSeedCatalog.PatternCodeSet.Contains(patternCode))
                {
                    issues.Add(new(key, "G3", $"Unknown ErrorPatternCode '{patternCode}'."));
                }

                string expectedPrefix = $"{SampleQuestionSeedCatalog.KeyPrefix}-{patternCode}-{item.ContentLevel}-";
                if (!key.StartsWith(expectedPrefix, StringComparison.Ordinal))
                {
                    issues.Add(new(key, "G3", $"ExternalKey '{key}' does not match pattern '{patternCode}' and level '{item.ContentLevel}'."));
                }

                (string, ContentLevel) bucket = (patternCode, item.ContentLevel);
                bucketCounts[bucket] = bucketCounts.GetValueOrDefault(bucket) + 1;
            }

            // G4: Content structure
            string content = item.Content ?? string.Empty;
            if (string.IsNullOrWhiteSpace(content))
            {
                issues.Add(new(key, "G4", "Content cannot be empty."));
            }
            else
            {
                int blankCount = BlankRegex().Matches(content).Count;
                if (blankCount != 1)
                {
                    issues.Add(new(key, "G4", $"Content must contain exactly one '___' blank (found {blankCount})."));
                }

                if (content.Contains('{') || content.Contains('}'))
                {
                    issues.Add(new(key, "G4", "Content contains unresolved template placeholder braces."));
                }

                if (content.Contains("  ", StringComparison.Ordinal))
                {
                    issues.Add(new(key, "G4", "Content contains double spaces."));
                }

                if (content != content.Trim())
                {
                    issues.Add(new(key, "G4", "Content has leading or trailing whitespace."));
                }

                char firstChar = content[0];
                if (!char.IsUpper(firstChar) && firstChar != '"' && firstChar != '_')
                {
                    issues.Add(new(key, "G4", $"Content must start with an uppercase letter or blank (starts with '{firstChar}')."));
                }

                char lastChar = content[^1];
                if (lastChar is not ('.' or '?' or '!'))
                {
                    issues.Add(new(key, "G4", $"Content must end with '.', '?' or '!' (ends with '{lastChar}')."));
                }
            }

            // G6: Unique content across entire seed
            string normalizedContent = NormalizeWhitespace(content);
            if (!string.IsNullOrEmpty(normalizedContent) && !seenContents.Add(normalizedContent))
            {
                issues.Add(new(key, "G6", $"Duplicate question content: '{content}'."));
            }

            // G5: Options count, single correct, distinct texts
            int expectedOptions = SampleQuestionSeedCatalog.ExpectedOptionCount(item.ContentLevel);
            AnswerOptionInput? correctOption = null;
            if (item.AnswerOptions is null || item.AnswerOptions.Count != expectedOptions)
            {
                issues.Add(new(key, "G5", $"Expected {expectedOptions} options for {item.ContentLevel}, found {item.AnswerOptions?.Count ?? 0}."));
            }
            else
            {
                int correctCount = item.AnswerOptions.Count(static o => o.IsCorrect);
                if (correctCount != 1)
                {
                    issues.Add(new(key, "G5", $"Expected exactly 1 correct option, found {correctCount}."));
                }
                else
                {
                    correctOption = item.AnswerOptions.First(static o => o.IsCorrect);
                }

                var seenOpts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (AnswerOptionInput opt in item.AnswerOptions)
                {
                    if (string.IsNullOrWhiteSpace(opt.Text))
                    {
                        issues.Add(new(key, "G5", "Answer option text cannot be empty."));
                    }
                    else
                    {
                        if (opt.Text != opt.Text.Trim())
                        {
                            issues.Add(new(key, "G5", $"Option '{opt.Text}' has leading/trailing whitespace."));
                        }

                        if (!seenOpts.Add(opt.Text.Trim()))
                        {
                            issues.Add(new(key, "G5", $"Duplicate option '{opt.Text}'."));
                        }

                        if (opt.Text.Length > 500)
                        {
                            issues.Add(new(key, "G8", $"Option '{opt.Text}' exceeds 500 characters."));
                        }
                    }
                }
            }

            // G7: ExplanationVi in Vietnamese, mentions correct answer, length 40..600
            string explanation = item.ExplanationVi ?? string.Empty;
            if (explanation.Length < 40 || explanation.Length > 600)
            {
                issues.Add(new(key, "G7", $"ExplanationVi length must be 40..600 chars (found {explanation.Length})."));
            }

            if (!ContainsVietnameseDiacritics(explanation))
            {
                issues.Add(new(key, "G7", "ExplanationVi must be written in Vietnamese with diacritics."));
            }

            if (correctOption is not null &&
                !string.IsNullOrWhiteSpace(correctOption.Text) &&
                !explanation.Contains(correctOption.Text, StringComparison.OrdinalIgnoreCase))
            {
                issues.Add(new(key, "G7", $"ExplanationVi must reference the correct answer '{correctOption.Text}'."));
            }

            // G8: Length & word-count sanity
            if (content.Length > 2000)
            {
                issues.Add(new(key, "G8", "Content exceeds 2000 characters."));
            }

            int wordCount = CountWords(content);
            if (wordCount < 4 || wordCount > 45)
            {
                issues.Add(new(key, "G8", $"Content word count {wordCount} is outside reasonable bounds (4..45)."));
            }

            // G9: Completed sentence article check (a/an before following word)
            if (correctOption is not null && !string.IsNullOrWhiteSpace(content))
            {
                string filled = FillBlank(content, correctOption.Text);
                ValidateArticleAgreementInSentence(key, filled, issues);
            }

            // G10: Domain invariant check via Question.Create
            try
            {
                List<AnswerOption> domainOptions = QuestionMappings.ToDomainOptions(item.AnswerOptions);
                List<ErrorPatternCode> domainPatterns = QuestionMappings.ToDomainPatterns(item.ErrorPatternCodes);
                _ = Question.Create(
                    Guid.NewGuid(),
                    content,
                    item.ContentLevel,
                    explanation,
                    QuestionSource.SampleSeed,
                    domainOptions,
                    domainPatterns,
                    FixedValidationInstant,
                    key);
            }
            catch (DomainException ex)
            {
                issues.Add(new(key, "G10", $"Domain validation failed: {ex.Error.Code} - {ex.Error.Message}"));
            }

            // Pattern-specific rules
            if (correctOption is not null && item.ErrorPatternCodes is { Count: 1 })
            {
                ValidatePatternSpecificRule(key, item.ErrorPatternCodes[0], content, correctOption.Text, item.AnswerOptions!, issues);
            }
        }

        // G1: Complete catalog check (38 x 6 x 50 = 11,400)
        if (requireCompleteCatalog)
        {
            if (items.Count != SampleQuestionSeedCatalog.ExpectedTotalCount)
            {
                issues.Add(new(
                    "CATALOG",
                    "G1",
                    $"Expected {SampleQuestionSeedCatalog.ExpectedTotalCount} total questions, found {items.Count}."));
            }

            foreach (string pattern in SampleQuestionSeedCatalog.AllPatternCodes)
            {
                foreach (ContentLevel level in SampleQuestionSeedCatalog.AllLevels)
                {
                    int count = bucketCounts.GetValueOrDefault((pattern, level));
                    if (count != SampleQuestionSeedCatalog.QuestionsPerPatternPerLevel)
                    {
                        issues.Add(new(
                            $"{pattern}-{level}",
                            "G1",
                            $"Bucket ({pattern}, {level}) has {count} questions, expected {SampleQuestionSeedCatalog.QuestionsPerPatternPerLevel}."));
                    }
                }
            }
        }

        return new SampleSeedValidationReport(items.Count, issues);
    }

    private static void ValidatePatternSpecificRule(
        string key,
        string patternCode,
        string content,
        string correct,
        IReadOnlyList<AnswerOptionInput> options,
        List<SampleSeedValidationIssue> issues)
    {
        List<string> distractors = options.Where(static o => !o.IsCorrect).Select(static o => o.Text).ToList();

        switch (patternCode)
        {
            case "FOR_SINCE_CONFUSION":
                if (!correct.Equals("for", StringComparison.OrdinalIgnoreCase) &&
                    !correct.Equals("since", StringComparison.OrdinalIgnoreCase))
                {
                    issues.Add(new(key, "P-FOR_SINCE", $"Correct answer must be 'for' or 'since', got '{correct}'."));
                }
                else
                {
                    string opposite = correct.Equals("for", StringComparison.OrdinalIgnoreCase) ? "since" : "for";
                    if (!distractors.Any(d => d.Equals(opposite, StringComparison.OrdinalIgnoreCase)))
                    {
                        issues.Add(new(key, "P-FOR_SINCE", $"Distractors must include '{opposite}'."));
                    }
                }

                break;

            case "ARTICLE_A_AN_CONFUSION":
                if (!correct.Equals("a", StringComparison.OrdinalIgnoreCase) &&
                    !correct.Equals("an", StringComparison.OrdinalIgnoreCase))
                {
                    issues.Add(new(key, "P-A_AN", $"Correct answer must be 'a' or 'an', got '{correct}'."));
                }
                else
                {
                    string opposite = correct.Equals("a", StringComparison.OrdinalIgnoreCase) ? "an" : "a";
                    if (!distractors.Any(d => d.Equals(opposite, StringComparison.OrdinalIgnoreCase)))
                    {
                        issues.Add(new(key, "P-A_AN", $"Distractors must include '{opposite}'."));
                    }

                    if (distractors.Any(d => d.Equals("the", StringComparison.OrdinalIgnoreCase)))
                    {
                        issues.Add(new(key, "P-A_AN", "Distractor 'the' is forbidden in ARTICLE_A_AN_CONFUSION to avoid ambiguity."));
                    }
                }

                break;

            case "ARTICLE_MISSING":
                if (!correct.Equals("a", StringComparison.OrdinalIgnoreCase) &&
                    !correct.Equals("an", StringComparison.OrdinalIgnoreCase) &&
                    !correct.Equals("the", StringComparison.OrdinalIgnoreCase))
                {
                    issues.Add(new(key, "P-ART_MISS", $"Correct answer must be 'a', 'an', or 'the', got '{correct}'."));
                }

                if (!distractors.Any(d => d.Contains("no article", StringComparison.OrdinalIgnoreCase) || d == "Ø"))
                {
                    issues.Add(new(key, "P-ART_MISS", "Distractors must include '(no article)' or 'Ø'."));
                }

                break;

            case "ARTICLE_UNNECESSARY_THE":
                if (!correct.Contains("no article", StringComparison.OrdinalIgnoreCase) && correct != "Ø")
                {
                    issues.Add(new(key, "P-ART_THE", $"Correct answer must be '(no article)' or 'Ø', got '{correct}'."));
                }

                if (!distractors.Any(d => d.Equals("the", StringComparison.OrdinalIgnoreCase)))
                {
                    issues.Add(new(key, "P-ART_THE", "Distractors must include 'the'."));
                }

                break;

            case "PREPOSITION_TIME_IN_ON_AT":
                if (!TimePrepositions.Contains(correct))
                {
                    issues.Add(new(key, "P-PREP_TIME", $"Correct answer must be in/on/at, got '{correct}'."));
                }

                break;

            case "PREPOSITION_PLACE_IN_ON_AT":
                if (!PlacePrepositions.Contains(correct))
                {
                    issues.Add(new(key, "P-PREP_PLACE", $"Correct answer must be in/on/at, got '{correct}'."));
                }

                break;

            case "THIRD_PERSON_S_MISSING":
                if (!correct.EndsWith("s", StringComparison.OrdinalIgnoreCase) &&
                    !correct.Equals("has", StringComparison.OrdinalIgnoreCase) &&
                    !correct.Equals("does", StringComparison.OrdinalIgnoreCase))
                {
                    issues.Add(new(key, "P-3PS", $"Third-person singular verb '{correct}' must end in -s/-es or be 'has'/'does'."));
                }

                break;

            case "PAST_TENSE_MISSING_ED":
                if (!correct.EndsWith("ed", StringComparison.OrdinalIgnoreCase))
                {
                    issues.Add(new(key, "P-PAST_ED", $"Regular past verb '{correct}' must end in -ed."));
                }

                break;

            case "IRREGULAR_PAST_FORM_ERROR":
                if (!IrregularPastForms.Contains(correct))
                {
                    issues.Add(new(key, "P-IRREG", $"Correct answer '{correct}' is not in known irregular V2/V3 list."));
                }

                if (!distractors.Any(d => d.EndsWith("ed", StringComparison.OrdinalIgnoreCase)))
                {
                    issues.Add(new(key, "P-IRREG", "Distractors must include a regularized '-ed' form."));
                }

                break;

            case "CONTINUOUS_STATIVE_VERB_MISUSE":
                if (correct.Contains("ing", StringComparison.OrdinalIgnoreCase))
                {
                    issues.Add(new(key, "P-STATIVE", $"Stative verb correct answer '{correct}' should not be progressive (-ing)."));
                }

                if (!distractors.Any(d => d.Contains("ing", StringComparison.OrdinalIgnoreCase)))
                {
                    issues.Add(new(key, "P-STATIVE", "Distractors must include a progressive (-ing) misuse."));
                }

                break;

            case "COPULA_BE_MISSING":
                if (!CopulaBeRegex().IsMatch(correct))
                {
                    issues.Add(new(key, "P-COPULA", $"Correct answer '{correct}' must contain a form of 'be'."));
                }

                break;

            case "MODAL_VERB_CONJUGATION_ERROR":
                if (correct.StartsWith("to ", StringComparison.OrdinalIgnoreCase) ||
                    (correct.EndsWith("ing", StringComparison.OrdinalIgnoreCase) &&
                     !correct.Equals("bring", StringComparison.OrdinalIgnoreCase) &&
                     !correct.Equals("sing", StringComparison.OrdinalIgnoreCase) &&
                     !correct.Equals("ring", StringComparison.OrdinalIgnoreCase)) ||
                    correct.EndsWith("ed", StringComparison.OrdinalIgnoreCase))
                {
                    issues.Add(new(key, "P-MODAL", $"Verb after modal '{correct}' must be bare infinitive."));
                }

                break;

            case "ED_ING_ADJECTIVE_CONFUSION":
                if (!correct.EndsWith("ed", StringComparison.OrdinalIgnoreCase) &&
                    !correct.EndsWith("ing", StringComparison.OrdinalIgnoreCase))
                {
                    issues.Add(new(key, "P-ED_ING", $"Correct answer '{correct}' must end in -ed or -ing."));
                }

                break;

            case "COMPARATIVE_DOUBLE_MARKING":
                if (DoubleComparativeRegex().IsMatch(correct))
                {
                    issues.Add(new(key, "P-COMP", $"Correct answer '{correct}' itself contains double comparative/superlative."));
                }

                if (!distractors.Any(d => DoubleComparativeRegex().IsMatch(d)))
                {
                    issues.Add(new(key, "P-COMP", "Distractors must include a double comparative/superlative form."));
                }

                break;

            case "POSSESSIVE_APOSTROPHE_MISSING":
                if (!correct.Contains('\'') && !correct.Equals("its", StringComparison.OrdinalIgnoreCase))
                {
                    issues.Add(new(key, "P-POSS", $"Correct answer '{correct}' should demonstrate possessive apostrophe or 'its'."));
                }

                break;

            case "PREPOSITION_FOLLOWED_BY_BARE_VERB":
                if (!correct.EndsWith("ing", StringComparison.OrdinalIgnoreCase))
                {
                    issues.Add(new(key, "P-PREP_ING", $"Verb after preposition '{correct}' must be a gerund (-ing)."));
                }

                break;

            case "RELATIVE_PRONOUN_CONFUSION":
                if (!RelativeMarkers.Contains(correct))
                {
                    issues.Add(new(key, "P-REL", $"Correct answer '{correct}' is not a valid relative pronoun/adverb."));
                }

                break;

            case "ALTHOUGH_BUT_DOUBLE_CONJUNCTION":
                if (correct.Contains("but", StringComparison.OrdinalIgnoreCase) &&
                    content.Contains("although", StringComparison.OrdinalIgnoreCase))
                {
                    issues.Add(new(key, "P-DBL_CONJ", "Correct answer must not pair 'although' with 'but'."));
                }

                bool hasConcessiveLead =
                    content.Contains("although", StringComparison.OrdinalIgnoreCase) ||
                    content.Contains("even though", StringComparison.OrdinalIgnoreCase) ||
                    content.Contains("though", StringComparison.OrdinalIgnoreCase) ||
                    content.Contains("whereas", StringComparison.OrdinalIgnoreCase);

                if (hasConcessiveLead && distractors.Any(static d =>
                        d.Trim().Equals("yet", StringComparison.OrdinalIgnoreCase) ||
                        d.TrimStart().StartsWith("yet ", StringComparison.OrdinalIgnoreCase)))
                {
                    issues.Add(new(key, "P-DBL_CONJ", "Distractors must not use 'yet' after a concessive clause because it can be valid in formal/emphatic English."));
                }

                break;

            case "THERE_IS_ARE_VS_HAVE_CONFUSION":
                if (!correct.Contains("there", StringComparison.OrdinalIgnoreCase))
                {
                    issues.Add(new(key, "P-THERE", $"Correct answer '{correct}' must use existential 'there'."));
                }

                if (!distractors.Any(d =>
                        d.Contains("have", StringComparison.OrdinalIgnoreCase) ||
                        d.Contains("has", StringComparison.OrdinalIgnoreCase) ||
                        d.Contains("had", StringComparison.OrdinalIgnoreCase)))
                {
                    issues.Add(new(key, "P-THERE", "Distractors must include a 'have/has/had' confusion."));
                }

                break;
        }
    }

    private static void ValidateArticleAgreementInSentence(
        string key,
        string sentence,
        List<SampleSeedValidationIssue> issues)
    {
        foreach (Match match in ArticleFollowedByWordRegex().Matches(sentence))
        {
            string article = match.Groups[1].Value;
            // Skip capitalized "An" or "A" in the middle of a sentence (e.g., proper nouns like "Hoi An")
            if (match.Index > 0 && char.IsUpper(article[0]))
            {
                continue;
            }

            string nextWord = match.Groups[2].Value;
            bool requiresAn = StartsWithVowelSound(nextWord);

            if (article.Equals("a", StringComparison.OrdinalIgnoreCase) && requiresAn)
            {
                issues.Add(new(key, "G9", $"Article mismatch in completed sentence: '{article} {nextWord}' should use 'an'."));
            }
            else if (article.Equals("an", StringComparison.OrdinalIgnoreCase) && !requiresAn)
            {
                issues.Add(new(key, "G9", $"Article mismatch in completed sentence: '{article} {nextWord}' should use 'a'."));
            }
        }
    }

    public static bool StartsWithVowelSound(string word)
    {
        if (string.IsNullOrWhiteSpace(word))
        {
            return false;
        }

        string cleaned = word.Trim();
        if (VowelSoundExceptionsStartingWithConsonant.Contains(cleaned))
        {
            return true;
        }

        if (ConsonantSoundExceptionsStartingWithVowel.Contains(cleaned))
        {
            return false;
        }

        char first = char.ToLowerInvariant(cleaned[0]);
        return first is 'a' or 'e' or 'i' or 'o' or 'u';
    }

    private static string FillBlank(string content, string answer)
    {
        if (answer.Contains("no article", StringComparison.OrdinalIgnoreCase) || answer == "Ø")
        {
            return BlankRegex().Replace(content, string.Empty, 1).Replace("  ", " ", StringComparison.Ordinal).Trim();
        }

        return BlankRegex().Replace(content, answer, 1);
    }

    private static bool ContainsVietnameseDiacritics(string text)
    {
        foreach (char ch in text)
        {
            if (ch > 127)
            {
                UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (cat is UnicodeCategory.LowercaseLetter or UnicodeCategory.UppercaseLetter)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static string NormalizeWhitespace(string value)
    {
        return WhitespaceRegex().Replace(value.Trim(), " ");
    }

    private static int CountWords(string content)
    {
        return content.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
    }

    [GeneratedRegex(@"^SEED-V1-[A-Z][A-Z0-9_]*-(A1|A2|B1|B2|C1|C2)-\d{3}$", RegexOptions.Compiled)]
    private static partial Regex ExternalKeyRegex();

    [GeneratedRegex(@"___", RegexOptions.Compiled)]
    private static partial Regex BlankRegex();

    [GeneratedRegex(@"\s+", RegexOptions.Compiled)]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"\b(a|an)\s+([A-Za-z][A-Za-z0-9'-]*)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex ArticleFollowedByWordRegex();

    [GeneratedRegex(@"\b(am|is|are|was|were|be|been|being)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex CopulaBeRegex();

    [GeneratedRegex(@"\b(more\s+\w+er|most\s+\w+est|more\s+better|more\s+worse|most\s+best|most\s+worst)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex DoubleComparativeRegex();
}
