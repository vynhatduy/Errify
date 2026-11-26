using Errify.ErrorAnalysis.Domain.Entities;

namespace Errify.ErrorAnalysis.Domain.Seed;

public static class StarterTaxonomyV1
{
    public const int TaxonomyVersion = 1;

    private static readonly Skill VerbTenses = CreateSkill(
        "GRAMMAR_VERB_TENSES",
        "Thì và thể của động từ",
        "Verb Tenses and Aspect",
        "Grammar");

    private static readonly Skill SubjectVerbAgreement = CreateSkill(
        "GRAMMAR_SUBJECT_VERB_AGREEMENT",
        "Hòa hợp chủ ngữ và động từ",
        "Subject-Verb Agreement",
        "Grammar");

    private static readonly Skill Articles = CreateSkill(
        "GRAMMAR_ARTICLES",
        "Mạo từ và lượng từ",
        "Articles and Determiners",
        "Grammar");

    private static readonly Skill Prepositions = CreateSkill(
        "GRAMMAR_PREPOSITIONS",
        "Giới từ",
        "Prepositions",
        "Grammar");

    private static readonly Skill WordForm = CreateSkill(
        "GRAMMAR_WORD_FORM",
        "Từ loại và cấu tạo từ",
        "Word Formation and Parts of Speech",
        "Vocabulary");

    private static readonly Skill ModifiersParticiples = CreateSkill(
        "GRAMMAR_MODIFIERS_PARTICIPLES",
        "Tính từ phân từ và cấu trúc so sánh",
        "Participles and Comparisons",
        "Grammar");

    private static readonly Skill VerbPatterns = CreateSkill(
        "GRAMMAR_VERB_PATTERNS",
        "Danh động từ và động từ nguyên mẫu",
        "Gerunds and Infinitives",
        "Grammar");

    private static readonly Skill ClausesConditionals = CreateSkill(
        "GRAMMAR_CLAUSES_CONDITIONALS",
        "Câu điều kiện và mệnh đề quan hệ",
        "Conditionals and Relative Clauses",
        "Grammar");

    private static readonly Skill PassiveVoice = CreateSkill(
        "GRAMMAR_PASSIVE_VOICE",
        "Câu bị động và trợ động từ",
        "Passive Voice and Auxiliaries",
        "Grammar");

    private static readonly Skill SyntaxWordOrder = CreateSkill(
        "GRAMMAR_SYNTAX_WORD_ORDER",
        "Cấu trúc câu và trật tự từ",
        "Sentence Structure and Word Order",
        "Syntax");

    private static readonly Skill CollocationUsage = CreateSkill(
        "VOCABULARY_COLLOCATION_USAGE",
        "Kết hợp từ và chọn từ theo ngữ cảnh",
        "Collocations and Lexical Choice",
        "Vocabulary");

    private static readonly Skill SpellingPunctuation = CreateSkill(
        "MECHANICS_SPELLING_PUNCTUATION",
        "Chính tả và quy chuẩn viết",
        "Spelling and Orthography",
        "Mechanics");

    public static IReadOnlyCollection<Skill> Skills { get; } = Array.AsReadOnly(
    [
        VerbTenses,
        SubjectVerbAgreement,
        Articles,
        Prepositions,
        WordForm,
        ModifiersParticiples,
        VerbPatterns,
        ClausesConditionals,
        PassiveVoice,
        SyntaxWordOrder,
        CollocationUsage,
        SpellingPunctuation
    ]);

    public static IReadOnlyCollection<ErrorPattern> ErrorPatterns { get; } = Array.AsReadOnly(
    [
        // 1-5: Verb Tenses & Aspect
        CreatePattern(
            "PERFECT_VS_PAST_SIMPLE",
            "Nhầm hiện tại hoàn thành và quá khứ đơn",
            "Present Perfect vs. Past Simple Confusion",
            "Dùng sai giữa thì hiện tại hoàn thành và quá khứ đơn khi có hoặc không có mốc thời gian xác định trong quá khứ.",
            "Confusing Present Perfect and Past Simple with definite or indefinite past time references.",
            severity: 2,
            VerbTenses),

        CreatePattern(
            "PAST_TENSE_MISSING_ED",
            "Quên chia động từ quá khứ đơn",
            "Missing Past Tense Verb Form",
            "Giữ nguyên động từ nguyên mẫu thay vì chia thì quá khứ đơn cho sự việc đã kết thúc trong quá khứ.",
            "Using the base verb form instead of the past simple form for completed past actions.",
            severity: 2,
            VerbTenses),

        CreatePattern(
            "IRREGULAR_PAST_FORM_ERROR",
            "Chia sai động từ bất quy tắc",
            "Irregular Past Verb Form Error",
            "Thêm đuôi -ed vào động từ bất quy tắc hoặc nhầm lẫn giữa dạng V2 và V3.",
            "Regularizing an irregular verb with -ed or confusing past simple (V2) and past participle (V3) forms.",
            severity: 2,
            VerbTenses),

        CreatePattern(
            "CONTINUOUS_STATIVE_VERB_MISUSE",
            "Dùng thì tiếp diễn với động từ trạng thái",
            "Progressive Aspect with Stative Verb",
            "Chia các động từ chỉ trạng thái như know, believe, own ở dạng V-ing tiếp diễn không phù hợp ngữ cảnh.",
            "Using progressive (-ing) forms with stative verbs such as know, believe, or own.",
            severity: 2,
            VerbTenses),

        CreatePattern(
            "FUTURE_WILL_VS_GOING_TO_ERROR",
            "Sai cấu trúc diễn đạt tương lai",
            "Future Form Misuse",
            "Thiếu trợ động từ will/be going to hoặc chia động từ sau will không ở dạng nguyên mẫu.",
            "Omitting future auxiliaries or conjugating the main verb after will/be going to.",
            severity: 1,
            VerbTenses),

        // 6-9: Subject-Verb Agreement & Conjugation
        CreatePattern(
            "THIRD_PERSON_S_MISSING",
            "Quên chia -s/-es ngôi thứ ba số ít",
            "Missing Third-Person Singular -s/-es",
            "Thiếu hậu tố -s/-es ở động từ thì hiện tại đơn khi chủ ngữ là ngôi thứ ba số ít (he, she, it, danh từ số ít).",
            "Omitting the -s/-es inflection on present simple verbs with third-person singular subjects.",
            severity: 2,
            SubjectVerbAgreement),

        CreatePattern(
            "SUBJECT_VERB_PLURAL_MISMATCH",
            "Hòa hợp số ít và số nhiều giữa chủ - vị",
            "Subject-Verb Number Disagreement",
            "Chia động từ không khớp với số ít hoặc số nhiều của chủ ngữ chính, đặc biệt khi có cụm giới từ chen giữa.",
            "Mismatching verb number with the head noun of the subject, especially across intervening prepositional phrases.",
            severity: 2,
            SubjectVerbAgreement),

        CreatePattern(
            "COPULA_BE_MISSING",
            "Thiếu động từ to-be trước tính từ hoặc danh từ",
            "Missing Copula Verb Be",
            "Bỏ sót am/is/are/was/were khi vị ngữ là tính từ hoặc danh từ do ảnh hưởng cấu trúc câu tiếng Việt.",
            "Omitting the copula verb be before predicate adjectives or nouns due to Vietnamese L1 transfer.",
            severity: 3,
            SubjectVerbAgreement, SyntaxWordOrder),

        CreatePattern(
            "MODAL_VERB_CONJUGATION_ERROR",
            "Chia động từ sau động từ khuyết thiếu",
            "Conjugated Verb After Modal",
            "Thêm -s, -ed, to hoặc -ing cho động từ đứng sau can, could, should, must, may, might.",
            "Inflecting the verb or adding 'to' after a modal auxiliary such as can, should, or must.",
            severity: 2,
            PassiveVoice, SubjectVerbAgreement),

        // 10-13: Articles & Determiners
        CreatePattern(
            "ARTICLE_MISSING",
            "Thiếu mạo từ a/an/the",
            "Missing Article Before Countable Noun",
            "Bỏ sót mạo từ a/an/the trước danh từ đếm được số ít hoặc đối tượng đã xác định trong câu.",
            "Omitting an obligatory article (a, an, or the) before a singular countable or contextually definite noun.",
            severity: 2,
            Articles),

        CreatePattern(
            "ARTICLE_UNNECESSARY_THE",
            "Dùng thừa mạo từ the",
            "Unnecessary Definite Article The",
            "Thêm mạo từ 'the' trước danh từ số nhiều hoặc danh từ không đếm được khi nói chung chung.",
            "Inserting 'the' before plural or uncountable nouns used in a generic sense.",
            severity: 1,
            Articles),

        CreatePattern(
            "ARTICLE_A_AN_CONFUSION",
            "Nhầm lẫn giữa mạo từ a và an",
            "Confusion Between A and An",
            "Chọn sai a/an dựa vào chữ cái viết thay vì âm nguyên âm hoặc phụ âm khi phát âm (ví dụ an hour, a university).",
            "Selecting 'a' or 'an' by spelling letter instead of initial vowel or consonant sound.",
            severity: 1,
            Articles),

        CreatePattern(
            "COUNTABLE_UNCOUNTABLE_QUANTIFIER_ERROR",
            "Sai danh từ không đếm được hoặc lượng từ",
            "Uncountable Noun Pluralization or Quantifier Error",
            "Thêm -s vào danh từ không đếm được (information, advice, equipment) hoặc nhầm many/much, few/little.",
            "Pluralizing uncountable nouns or pairing countable/uncountable nouns with mismatched quantifiers.",
            severity: 2,
            Articles, WordForm),

        // 14-17: Prepositions
        CreatePattern(
            "FOR_SINCE_CONFUSION",
            "Nhầm lẫn giữa for và since",
            "Confusion Between For and Since",
            "Dùng nhầm 'for' với mốc thời gian cụ thể hoặc 'since' với khoảng thời gian kéo dài.",
            "Using 'for' with a starting point in time or 'since' with a duration of time.",
            severity: 2,
            Prepositions, VerbTenses),

        CreatePattern(
            "PREPOSITION_TIME_IN_ON_AT",
            "Sai giới từ chỉ thời gian in/on/at",
            "Incorrect Time Preposition",
            "Dùng sai in, on, at với giờ giấc, thứ ngày, tháng năm hoặc các buổi trong ngày.",
            "Misusing in, on, or at with clock times, calendar days, months, or years.",
            severity: 1,
            Prepositions),

        CreatePattern(
            "PREPOSITION_PLACE_IN_ON_AT",
            "Sai giới từ chỉ nơi chốn in/on/at",
            "Incorrect Place Preposition",
            "Nhầm lẫn giới từ chỉ không gian, bề mặt hoặc điểm địa lý như in, on, at.",
            "Confusing spatial prepositions in, on, and at for enclosed spaces, surfaces, or specific points.",
            severity: 1,
            Prepositions),

        CreatePattern(
            "PREPOSITION_OMISSION_OR_REDUNDANT",
            "Thiếu hoặc thừa giới từ đi kèm động từ",
            "Missing or Redundant Preposition",
            "Bỏ sót giới từ bắt buộc (listen to, depend on) hoặc thêm thừa giới từ sau ngoại động từ (discuss about, marry with).",
            "Omitting required verb prepositions or inserting redundant prepositions after transitive verbs.",
            severity: 2,
            Prepositions, CollocationUsage),

        // 18-21: Word Form & Parts of Speech
        CreatePattern(
            "WORD_FORM_ERROR",
            "Dùng sai từ loại",
            "Wrong Word Form or Part of Speech",
            "Sử dụng sai dạng danh từ, động từ, tính từ hoặc trạng từ cho vị trí ngữ pháp trong câu.",
            "Using an incorrect part of speech (noun, verb, adjective, or adverb) for the syntactic slot.",
            severity: 2,
            WordForm),

        CreatePattern(
            "ADVERB_VS_ADJECTIVE_CONFUSION",
            "Nhầm tính từ và trạng từ bổ nghĩa",
            "Adjective vs. Adverb Confusion",
            "Dùng tính từ để bổ nghĩa động từ thường (hoặc dùng trạng từ sau động từ liên kết như feel, look, seem).",
            "Using an adjective to modify an action verb or an adverb after a linking verb.",
            severity: 2,
            WordForm),

        CreatePattern(
            "PLURAL_NOUN_ENDING_MISSING",
            "Quên chia danh từ số nhiều",
            "Missing Plural Noun Ending",
            "Thiếu hậu tố -s/-es hoặc dạng số nhiều bất quy tắc sau số từ và lượng từ như many, several, two.",
            "Omitting plural noun inflection after numerals or plural determiners like many and several.",
            severity: 2,
            WordForm, SubjectVerbAgreement),

        CreatePattern(
            "PRONOUN_CASE_OR_REFERENCE_ERROR",
            "Sai cách dùng đại từ hoặc sở hữu",
            "Pronoun Case or Reference Error",
            "Nhầm đại từ chủ ngữ, tân ngữ, tính từ sở hữu hoặc đại từ phản thân trong câu.",
            "Confusing subject, object, possessive, or reflexive pronoun forms and antecedents.",
            severity: 2,
            WordForm, SyntaxWordOrder),

        // 22-24: Modifiers, Participles & Comparisons
        CreatePattern(
            "ED_ING_ADJECTIVE_CONFUSION",
            "Nhầm tính từ đuôi -ed và -ing",
            "Confusion Between -ed and -ing Adjectives",
            "Nhầm lẫn giữa tính từ mô tả cảm xúc chủ thể (-ed như bored, interested) và bản chất gây ra (-ing như boring, interesting).",
            "Confusing participial adjectives ending in -ed (experiencer) and -ing (stimulus).",
            severity: 2,
            ModifiersParticiples),

        CreatePattern(
            "COMPARATIVE_DOUBLE_MARKING",
            "Dùng trùng lặp so sánh hơn hoặc so sánh nhất",
            "Double Comparative or Superlative Error",
            "Kết hợp đồng thời more/most với tính từ đuôi -er/-est (ví dụ more better, most tallest) hoặc quên 'than'.",
            "Combining 'more'/'most' with '-er'/'-est' inflections or omitting required comparative markers.",
            severity: 2,
            ModifiersParticiples),

        CreatePattern(
            "POSSESSIVE_APOSTROPHE_MISSING",
            "Thiếu hoặc sai sở hữu cách",
            "Missing or Misplaced Possessive Apostrophe",
            "Thiếu dấu nháy sở hữu 's/s' khi biểu thị quan hệ sở hữu giữa danh từ hoặc nhầm its và it's.",
            "Omitting or misplacing possessive apostrophes ('s/s') or confusing its with it's.",
            severity: 1,
            ModifiersParticiples, SpellingPunctuation),

        // 25-27: Gerunds & Infinitives
        CreatePattern(
            "GERUND_VS_INFINITIVE_ERROR",
            "Nhầm danh động từ V-ing và to-V",
            "Gerund vs. Infinitive Confusion",
            "Chọn sai giữa V-ing và to-V sau động từ chính (ví dụ enjoy to do, decide doing).",
            "Choosing an infinitive instead of a gerund (or vice versa) after verbs with fixed complement patterns.",
            severity: 2,
            VerbPatterns),

        CreatePattern(
            "PREPOSITION_FOLLOWED_BY_BARE_VERB",
            "Dùng động từ nguyên mẫu sau giới từ",
            "Bare Verb Instead of Gerund After Preposition",
            "Dùng V nguyên mẫu hoặc to-V sau giới từ thay vì chuyển sang dạng V-ing (look forward to meeting, good at speaking).",
            "Using a base verb instead of a gerund (-ing) immediately after a preposition.",
            severity: 2,
            VerbPatterns, Prepositions),

        CreatePattern(
            "CAUSATIVE_BARE_VS_TO_INFINITIVE",
            "Sai dạng động từ sau cấu trúc sai khiến",
            "Infinitive Form Error in Causative Complements",
            "Nhầm giữa V nguyên mẫu không to và to-V trong cấu trúc make/let/help/ask/allow somebody do something.",
            "Using the wrong infinitive form (bare vs. to-infinitive) in causative and object-complement structures.",
            severity: 2,
            VerbPatterns),

        // 28-32: Conditionals, Passive & Relative Clauses
        CreatePattern(
            "CONDITIONAL_TENSE_MISMATCH",
            "Sai phối hợp thì trong câu điều kiện",
            "Conditional Tense Sequence Mismatch",
            "Dùng will/would sai vị trí trong mệnh đề if hoặc phối hợp sai thì giữa hai vế câu điều kiện loại 1, 2, 3.",
            "Misplacing will/would in the if-clause or mismatching verb tenses across conditional clauses.",
            severity: 2,
            ClausesConditionals, VerbTenses),

        CreatePattern(
            "PASSIVE_MISSING_BE_OR_V3",
            "Thiếu to-be hoặc sai V3 ở câu bị động",
            "Incomplete Passive Voice Form",
            "Bỏ sót trợ động từ be hoặc giữ động từ nguyên mẫu/V-ing thay vì phân từ hai (V3/V-ed) trong câu bị động.",
            "Omitting the auxiliary 'be' or failing to use the past participle (V3) in passive constructions.",
            severity: 3,
            PassiveVoice),

        CreatePattern(
            "PASSIVE_VS_ACTIVE_VOICE_ERROR",
            "Nhầm giữa câu chủ động và bị động",
            "Active vs. Passive Voice Misuse",
            "Dùng cấu trúc chủ động cho chủ ngữ chịu tác động (hoặc dùng bị động sai với nội động từ như happen, occur).",
            "Using active voice for an affected patient subject or passivizing intransitive verbs like happen.",
            severity: 2,
            PassiveVoice),

        CreatePattern(
            "RELATIVE_PRONOUN_CONFUSION",
            "Dùng sai đại từ hoặc trạng từ quan hệ",
            "Relative Pronoun Confusion",
            "Nhầm lẫn giữa who, whom, which, whose, that, where hoặc lặp lại tân ngữ trong mệnh đề quan hệ.",
            "Misusing relative pronouns/adverbs (who, which, whose, where) or retaining a resumptive pronoun.",
            severity: 2,
            ClausesConditionals),

        CreatePattern(
            "ALTHOUGH_BUT_DOUBLE_CONJUNCTION",
            "Dùng thừa liên từ kép Although...But",
            "Redundant Double Conjunction",
            "Dùng đồng thời although/though với but hoặc because với so trong cùng một câu ghép do dịch từ 'Tuy... nhưng...'.",
            "Using paired conjunctions such as 'although... but' or 'because... so' in the same sentence.",
            severity: 2,
            ClausesConditionals, SyntaxWordOrder),

        // 33-35: Syntax, Word Order & Negation/Questions
        CreatePattern(
            "WORD_ORDER_ADJECTIVE_NOUN",
            "Sai trật tự tính từ - danh từ hoặc trạng từ",
            "Adjective-Noun or Adverb Word Order Error",
            "Đặt tính từ sau danh từ (thói quen tiếng Việt) hoặc đặt sai vị trí trạng từ tần suất/đảo ngữ.",
            "Placing modifying adjectives after the head noun or misordering frequency adverbs.",
            severity: 2,
            SyntaxWordOrder),

        CreatePattern(
            "AUXILIARY_MISSING_IN_QUESTION_OR_NEGATION",
            "Thiếu trợ động từ trong câu hỏi hoặc phủ định",
            "Missing Auxiliary in Questions or Negations",
            "Quên dùng do/does/did hoặc đặt sai trật tự trợ động từ khi lập câu hỏi và câu phủ định.",
            "Omitting do/does/did auxiliaries or failing to invert subject and auxiliary in questions.",
            severity: 3,
            SyntaxWordOrder, PassiveVoice),

        CreatePattern(
            "THERE_IS_ARE_VS_HAVE_CONFUSION",
            "Nhầm cấu trúc There is/are với Have",
            "Existential There Is/Are vs. Have Confusion",
            "Dùng động từ have để diễn đạt sự tồn tại thay cho there is/there are do dịch trực tiếp từ tiếng Việt 'có...'.",
            "Using 'have' instead of existential 'there is/there are' due to literal Vietnamese translation.",
            severity: 2,
            SyntaxWordOrder, CollocationUsage),

        // 36-38: Collocations & Mechanics
        CreatePattern(
            "COLLOCATION_ERROR",
            "Sai kết hợp từ tự nhiên",
            "Unnatural Word Combination or Collocation Error",
            "Kết hợp sai động từ - danh từ hoặc tính từ - danh từ cố định (ví dụ do a mistake, make homework, strong rain).",
            "Pairing words unnaturally in fixed lexical collocations (e.g., do a mistake, make homework).",
            severity: 2,
            CollocationUsage),

        CreatePattern(
            "FALSE_FRIEND_WORD_CHOICE",
            "Dùng sai từ do dịch từng chữ hoặc nhầm nghĩa",
            "Literal L1 Translation or Lexical Choice Error",
            "Chọn từ không đúng sắc thái ngữ cảnh do dịch sát nghĩa tiếng Việt hoặc nhầm cặp từ dễ lẫn (borrow/lend, say/tell).",
            "Selecting an inaccurate word due to literal L1 translation or near-synonym confusion.",
            severity: 2,
            CollocationUsage),

        CreatePattern(
            "SPELLING_ERROR",
            "Lỗi chính tả và quy chuẩn viết",
            "Spelling or Basic Orthography Error",
            "Sai chính tả ký tự, thiếu/thừa chữ cái đôi khi thêm hậu tố, hoặc sai quy tắc viết hoa cơ bản.",
            "Misspelling words, dropping/doubling letters incorrectly on affixation, or basic capitalization errors.",
            severity: 1,
            SpellingPunctuation)
    ]);

    private static Skill CreateSkill(string code, string nameVi, string nameEn, string category)
    {
        Guid id = TaxonomyValidation.CreateDeterministicGuid($"Errify.ErrorAnalysis.Skill:{code}");
        return new Skill(id, code, nameVi, nameEn, category, isActive: true);
    }

    private static ErrorPattern CreatePattern(
        string code,
        string nameVi,
        string nameEn,
        string descriptionVi,
        string descriptionEn,
        int severity,
        params Skill[] skills)
    {
        Guid id = TaxonomyValidation.CreateDeterministicGuid($"Errify.ErrorAnalysis.ErrorPattern:v{TaxonomyVersion}:{code}");
        return ErrorPattern.Create(
            id,
            code,
            nameVi,
            nameEn,
            descriptionVi,
            descriptionEn,
            severity,
            TaxonomyVersion,
            skills,
            isActive: true);
    }
}
