using Errify.QuestionBank.Domain.Enums;

namespace Errify.QuestionBank.Application.SampleSeed;

public static class SampleQuestionSeedCatalog
{
    public const string SeedKey = "SAMPLE_QUESTIONS_V1";
    public const string KeyPrefix = "SEED-V1";
    public const int QuestionsPerPatternPerLevel = 50;

    public static readonly IReadOnlyList<ContentLevel> AllLevels =
    [
        ContentLevel.A1,
        ContentLevel.A2,
        ContentLevel.B1,
        ContentLevel.B2,
        ContentLevel.C1,
        ContentLevel.C2
    ];

    public static readonly IReadOnlyList<string> AllPatternCodes =
    [
        // Verb Tenses & Aspect (1-5)
        "PERFECT_VS_PAST_SIMPLE",
        "PAST_TENSE_MISSING_ED",
        "IRREGULAR_PAST_FORM_ERROR",
        "CONTINUOUS_STATIVE_VERB_MISUSE",
        "FUTURE_WILL_VS_GOING_TO_ERROR",

        // Subject-Verb Agreement & Conjugation (6-9)
        "THIRD_PERSON_S_MISSING",
        "SUBJECT_VERB_PLURAL_MISMATCH",
        "COPULA_BE_MISSING",
        "MODAL_VERB_CONJUGATION_ERROR",

        // Articles & Determiners (10-13)
        "ARTICLE_MISSING",
        "ARTICLE_UNNECESSARY_THE",
        "ARTICLE_A_AN_CONFUSION",
        "COUNTABLE_UNCOUNTABLE_QUANTIFIER_ERROR",

        // Prepositions (14-17)
        "FOR_SINCE_CONFUSION",
        "PREPOSITION_TIME_IN_ON_AT",
        "PREPOSITION_PLACE_IN_ON_AT",
        "PREPOSITION_OMISSION_OR_REDUNDANT",

        // Word Form & Parts of Speech (18-21)
        "WORD_FORM_ERROR",
        "ADVERB_VS_ADJECTIVE_CONFUSION",
        "PLURAL_NOUN_ENDING_MISSING",
        "PRONOUN_CASE_OR_REFERENCE_ERROR",

        // Modifiers, Participles & Comparisons (22-24)
        "ED_ING_ADJECTIVE_CONFUSION",
        "COMPARATIVE_DOUBLE_MARKING",
        "POSSESSIVE_APOSTROPHE_MISSING",

        // Gerunds & Infinitives (25-27)
        "GERUND_VS_INFINITIVE_ERROR",
        "PREPOSITION_FOLLOWED_BY_BARE_VERB",
        "CAUSATIVE_BARE_VS_TO_INFINITIVE",

        // Conditionals, Passive & Relative Clauses (28-32)
        "CONDITIONAL_TENSE_MISMATCH",
        "PASSIVE_MISSING_BE_OR_V3",
        "PASSIVE_VS_ACTIVE_VOICE_ERROR",
        "RELATIVE_PRONOUN_CONFUSION",
        "ALTHOUGH_BUT_DOUBLE_CONJUNCTION",

        // Syntax, Word Order & Negation/Questions (33-35)
        "WORD_ORDER_ADJECTIVE_NOUN",
        "AUXILIARY_MISSING_IN_QUESTION_OR_NEGATION",
        "THERE_IS_ARE_VS_HAVE_CONFUSION",

        // Collocations & Mechanics (36-38)
        "COLLOCATION_ERROR",
        "FALSE_FRIEND_WORD_CHOICE",
        "SPELLING_ERROR"
    ];

    public static readonly IReadOnlySet<string> PatternCodeSet =
        new HashSet<string>(AllPatternCodes, StringComparer.Ordinal);

    public static int ExpectedTotalCount =>
        AllPatternCodes.Count * AllLevels.Count * QuestionsPerPatternPerLevel;

    public static int ExpectedOptionCount(ContentLevel level)
    {
        return level is ContentLevel.A1 or ContentLevel.A2 ? 3 : 4;
    }

    public static string BuildExternalKey(string patternCode, ContentLevel level, int oneBasedIndex)
    {
        return $"{KeyPrefix}-{patternCode}-{level}-{oneBasedIndex:000}";
    }
}
