using Errify.QuestionBank.Domain.Enums;
using Errify.SampleSeedGenerator.Core;
using Errify.SampleSeedGenerator.Lexicon;

namespace Errify.SampleSeedGenerator.Recipes;

public static class ArticlesRecipes
{
    public static IReadOnlyList<IPatternRecipe> All() =>
    [
        new ArticleMissingRecipe(),
        new ArticleUnnecessaryTheRecipe(),
        new ArticleAAnConfusionRecipe(),
        new CountableUncountableQuantifierRecipe()
    ];

    // 10. ARTICLE_MISSING
    private sealed class ArticleMissingRecipe : IPatternRecipe
    {
        public string PatternCode => "ARTICLE_MISSING";

        private sealed record Predicate(string VerbPart, string CorrectArt, string NounRest, string[] Distractors, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Predicate[] predicates = level switch
            {
                ContentLevel.A1 =>
                [
                    new("needs", "a", "new notebook for English class.", ["(no article)", "an"], "Danh từ đếm được số ít 'notebook' chưa xác định cần mạo từ 'a'"),
                    new("has", "an", "orange in the lunchbox today.", ["(no article)", "a"], "Danh từ đếm được số ít 'orange' bắt đầu bằng âm nguyên âm cần 'an'"),
                    new("closed", "the", "front door before going to bed.", ["(no article)", "an"], "Cửa chính của ngôi nhà đã xác định rõ nên cần mạo từ 'the'"),
                    new("bought", "a", "warm jacket at the market yesterday.", ["(no article)", "an"], "Danh từ đếm được số ít 'jacket' nhắc lần đầu cần mạo từ 'a'"),
                    new("reads", "a", "short story every night before sleep.", ["(no article)", "an"], "Danh từ đếm được số ít 'story' cần mạo từ bất định 'a'")
                ],
                ContentLevel.A2 =>
                [
                    new("booked", "a", "quiet room overlooking the river.", ["(no article)", "an"], "Danh từ đếm được số ít 'room' lần đầu được nhắc cần mạo từ 'a'"),
                    new("sent", "an", "urgent email to the travel agency.", ["(no article)", "a"], "Cụm danh từ số ít 'urgent email' bắt đầu bằng âm nguyên âm cần 'an'"),
                    new("visited", "the", "largest museum in the city center.", ["(no article)", "a"], "Trước so sánh nhất 'largest museum' bắt buộc dùng mạo từ 'the'"),
                    new("borrowed", "a", "reliable dictionary from the school library.", ["(no article)", "an"], "Danh từ đếm được số ít 'dictionary' chưa xác định cần 'a'"),
                    new("found", "an", "empty seat near the bus window.", ["(no article)", "a"], "Cụm danh từ số ít 'empty seat' bắt đầu bằng âm nguyên âm cần 'an'")
                ],
                ContentLevel.B1 =>
                [
                    new("submitted", "a", "detailed proposal to the steering committee.", ["(no article)", "an", "some"], "Danh từ đếm được số ít 'proposal' nhắc lần đầu cần mạo từ 'a'"),
                    new("scheduled", "an", "online interview with the regional director.", ["(no article)", "a", "many"], "Cụm danh từ số ít 'online interview' bắt đầu bằng âm nguyên âm cần 'an'"),
                    new("reviewed", "the", "final contract that the legal team sent.", ["(no article)", "a", "an"], "Danh từ 'final contract' đã xác định bởi mệnh đề quan hệ nên cần 'the'"),
                    new("proposed", "a", "practical alternative to reduce packaging waste.", ["(no article)", "an", "few"], "Danh từ đếm được số ít 'alternative' đi với tính từ 'practical' cần 'a'"),
                    new("designed", "an", "interactive dashboard for tracking daily orders.", ["(no article)", "a", "several"], "Cụm danh từ số ít 'interactive dashboard' bắt đầu bằng âm nguyên âm cần 'an'")
                ],
                ContentLevel.B2 =>
                [
                    new("commissioned", "an", "independent audit of the supply network.", ["(no article)", "a", "many"], "Cụm danh từ số ít 'independent audit' bắt đầu bằng âm nguyên âm cần 'an'"),
                    new("authored", "a", "comprehensive roadmap for digital transformation.", ["(no article)", "an", "several"], "Danh từ đếm được số ít 'roadmap' chưa xác định bắt buộc có 'a'"),
                    new("addressed", "the", "root cause of the recurring latency spike.", ["(no article)", "a", "an"], "Cụm danh từ xác định cụ thể 'root cause of...' cần mạo từ 'the'"),
                    new("secured", "a", "multi-year grant for urban mobility research.", ["(no article)", "an", "much"], "Danh từ đếm được số ít 'grant' cần mạo từ bất định 'a'"),
                    new("negotiated", "an", "equitable compromise between both divisions.", ["(no article)", "a", "few"], "Cụm 'equitable compromise' bắt đầu bằng âm nguyên âm nên cần 'an'")
                ],
                ContentLevel.C1 =>
                [
                    new("drafted", "a", "nuanced critique of the proposed subsidy.", ["(no article)", "an", "several"], "Danh từ đếm được số ít 'critique' nhắc lần đầu cần mạo từ 'a'"),
                    new("established", "an", "interdisciplinary consortium on coastal resilience.", ["(no article)", "a", "many"], "Cụm danh từ số ít 'interdisciplinary consortium' cần 'an'"),
                    new("challenged", "the", "prevailing consensus on sovereign debt thresholds.", ["(no article)", "a", "an"], "Danh từ xác định 'prevailing consensus on...' bắt buộc có mạo từ 'the'"),
                    new("formulated", "a", "rigorous methodology for cross-national comparisons.", ["(no article)", "an", "much"], "Danh từ đếm được số ít 'methodology' cần mạo từ 'a'"),
                    new("delivered", "an", "incisive rebuttal during the parliamentary hearing.", ["(no article)", "a", "few"], "Cụm danh từ số ít 'incisive rebuttal' bắt đầu bằng âm nguyên âm cần 'an'")
                ],
                ContentLevel.C2 =>
                [
                    new("articulated", "a", "compelling rationale for countercyclical capital buffers.", ["(no article)", "an", "several"], "Danh từ đếm được số ít 'rationale' cần mạo từ bất định 'a'"),
                    new("published", "an", "exhaustive treatise on comparative federalism.", ["(no article)", "a", "many"], "Cụm danh từ số ít 'exhaustive treatise' bắt đầu bằng âm nguyên âm cần 'an'"),
                    new("examined", "the", "constitutional validity of the emergency decree.", ["(no article)", "a", "an"], "Cụm 'constitutional validity of...' đã xác định rõ nên cần 'the'"),
                    new("devised", "a", "parsimonious framework for modeling systemic contagion.", ["(no article)", "an", "much"], "Danh từ đếm được số ít 'framework' chưa xác định cần 'a'"),
                    new("proposed", "an", "enforceable mechanism for sovereign debt arbitration.", ["(no article)", "a", "few"], "Cụm danh từ số ít 'enforceable mechanism' cần mạo từ 'an'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"ARTM-{level}", subjects, predicates, (subj, p, idx) =>
                new GeneratedSeedDraft(
                    $"ARTM-{level}-{idx:00}",
                    $"{subj} {p.VerbPart} ___ {p.NounRest}",
                    $"{p.RuleVi}; bỏ trống mạo từ là sai ngữ pháp, do đó chọn '{p.CorrectArt}'.",
                    p.CorrectArt,
                    p.Distractors));
        }
    }

    // 11. ARTICLE_UNNECESSARY_THE
    private sealed class ArticleUnnecessaryTheRecipe : IPatternRecipe
    {
        public string PatternCode => "ARTICLE_UNNECESSARY_THE";

        private sealed record GenericItem(string LeadIn, string GenericNounRest, string NounLabel);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            GenericItem[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("thinks that", "music makes daily life happier.", "music (danh từ không đếm được nói chung)"),
                    new("believes that", "dogs are loyal and friendly pets.", "dogs (danh từ số nhiều nói chung)"),
                    new("says that", "water is essential for good health.", "water (danh từ không đếm được nói chung)"),
                    new("knows that", "apples are rich in natural fiber.", "apples (danh từ số nhiều nói chung)"),
                    new("learns that", "sleep helps children grow strong.", "sleep (danh từ không đếm được nói chung)")
                ],
                ContentLevel.A2 =>
                [
                    new("agrees that", "patience is important when learning languages.", "patience (danh từ trừu tượng nói chung)"),
                    new("notes that", "bicycles reduce traffic noise in cities.", "bicycles (danh từ số nhiều nói chung)"),
                    new("believes that", "honesty builds lasting trust among friends.", "honesty (danh từ không đếm được nói chung)"),
                    new("explains that", "vegetables provide vital vitamins every day.", "vegetables (danh từ số nhiều nói chung)"),
                    new("says that", "coffee helps many workers stay alert.", "coffee (danh từ không đếm được nói chung)")
                ],
                ContentLevel.B1 =>
                [
                    new("argues that", "education creates wider economic opportunities.", "education (danh từ trừu tượng nói chung)"),
                    new("observes that", "electric vehicles are becoming more affordable.", "electric vehicles (danh từ số nhiều nói chung)"),
                    new("emphasizes that", "teamwork improves productivity in modern offices.", "teamwork (danh từ không đếm được nói chung)"),
                    new("believes that", "public libraries strengthen local communities.", "public libraries (danh từ số nhiều nói chung)"),
                    new("reminds staff that", "feedback should always remain constructive.", "feedback (danh từ không đếm được nói chung)")
                ],
                ContentLevel.B2 =>
                [
                    new("contends that", "inflation erodes household purchasing power.", "inflation (danh từ trừu tượng nói chung)"),
                    new("demonstrates that", "renewable technologies require stable grid storage.", "renewable technologies (danh từ số nhiều nói chung)"),
                    new("maintains that", "transparency fosters long-term investor confidence.", "transparency (danh từ không đếm được nói chung)"),
                    new("notes that", "autonomous systems still demand human oversight.", "autonomous systems (danh từ số nhiều nói chung)"),
                    new("stresses that", "innovation flourishes under predictable regulations.", "innovation (danh từ không đếm được nói chung)")
                ],
                ContentLevel.C1 =>
                [
                    new("asserts that", "biodiversity underpins global agricultural resilience.", "biodiversity (danh từ không đếm được nói chung)"),
                    new("demonstrates that", "algorithmic biases can amplify historical disparities.", "algorithmic biases (danh từ số nhiều nói chung)"),
                    new("argues that", "accountability remains indispensable in public administration.", "accountability (danh từ trừu tượng nói chung)"),
                    new("concludes that", "sovereign defaults carry severe cross-border spillovers.", "sovereign defaults (danh từ số nhiều nói chung)"),
                    new("maintains that", "diplomacy outperforms unilateral coercion in trade disputes.", "diplomacy (danh từ trừu tượng nói chung)")
                ],
                ContentLevel.C2 =>
                [
                    new("posits that", "legitimacy derives from procedural fairness rather than force.", "legitimacy (danh từ trừu tượng nói chung)"),
                    new("illustrates that", "systemic externalities cannot be priced by markets alone.", "systemic externalities (danh từ số nhiều nói chung)"),
                    new("contends that", "epistemic humility strengthens interdisciplinary scholarship.", "epistemic humility (danh từ trừu tượng nói chung)"),
                    new("argues that", "macroprudential safeguards mitigate procyclical credit booms.", "macroprudential safeguards (danh từ số nhiều nói chung)"),
                    new("maintains that", "jurisprudence evolves alongside shifting societal norms.", "jurisprudence (danh từ trừu tượng nói chung)")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"ARTT-{level}", subjects, items, (subj, item, idx) =>
                new GeneratedSeedDraft(
                    $"ARTT-{level}-{idx:00}",
                    $"{subj} {item.LeadIn} ___ {item.GenericNounRest}",
                    $"Khi dùng {item.NounLabel} để khái quát chung chung, không đặt mạo từ 'the' ở trước; do đó chọn '(no article)'.",
                    "(no article)",
                    ["the", "a", "an"]));
        }
    }

    // 12. ARTICLE_A_AN_CONFUSION
    private sealed class ArticleAAnConfusionRecipe : IPatternRecipe
    {
        public string PatternCode => "ARTICLE_A_AN_CONFUSION";

        private sealed record Phrase(string Verb, string CorrectArt, string NounPhrase, string FirstWord, string SoundNote);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Phrase[] phrases = level switch
            {
                ContentLevel.A1 =>
                [
                    new("waited for", "an", "hour at the train station.", "hour", "'hour' có âm 'h' câm, bắt đầu bằng âm nguyên âm /aʊ/"),
                    new("wants to attend", "a", "university in Hanoi next year.", "university", "'university' phát âm bắt đầu bằng phụ âm /j/"),
                    new("bought", "an", "umbrella before the rain started.", "umbrella", "'umbrella' bắt đầu bằng âm nguyên âm /ʌ/"),
                    new("wears", "a", "uniform to school every weekday.", "uniform", "'uniform' phát âm bắt đầu bằng phụ âm /j/"),
                    new("is", "an", "honest person in every situation.", "honest", "'honest' có âm 'h' câm, bắt đầu bằng âm nguyên âm /ɒ/")
                ],
                ContentLevel.A2 =>
                [
                    new("found", "a", "useful guidebook for the trip.", "useful", "'useful' phát âm bắt đầu bằng phụ âm /j/"),
                    new("received", "an", "honorable mention in the contest.", "honorable", "'honorable' có âm 'h' câm nên mở đầu bằng âm nguyên âm"),
                    new("visited", "a", "European city during last summer.", "European", "'European' phát âm bắt đầu bằng phụ âm /j/"),
                    new("completed", "an", "hourly check of the classroom lights.", "hourly", "'hourly' có âm 'h' câm nên mở đầu bằng âm nguyên âm"),
                    new("drove down", "a", "one-way street near the market.", "one-way", "'one-way' phát âm bắt đầu bằng phụ âm /w/")
                ],
                ContentLevel.B1 =>
                [
                    new("applied for", "an", "MBA program in Singapore.", "MBA", "'MBA' đọc là /ˌem.biːˈeɪ/, bắt đầu bằng âm nguyên âm /e/"),
                    new("designed", "a", "unique interface for mobile users.", "unique", "'unique' phát âm bắt đầu bằng phụ âm /j/"),
                    new("joined", "an", "NGO working on clean water projects.", "NGO", "'NGO' đọc là /ˌen.dʒiːˈəʊ/, bắt đầu bằng âm nguyên âm /e/"),
                    new("proposed", "a", "united strategy for the regional offices.", "united", "'united' phát âm bắt đầu bằng phụ âm /j/"),
                    new("requested", "an", "x-ray scan at the city hospital.", "x-ray", "'x-ray' đọc bắt đầu bằng âm nguyên âm /e/")
                ],
                ContentLevel.B2 =>
                [
                    new("conducted", "an", "HR review of onboarding procedures.", "HR", "'HR' đọc là /ˌeɪtʃˈɑːr/, bắt đầu bằng âm nguyên âm /eɪ/"),
                    new("drafted", "a", "unanimous resolution for the board.", "unanimous", "'unanimous' phát âm bắt đầu bằng phụ âm /j/"),
                    new("published", "an", "ESG benchmark for manufacturing firms.", "ESG", "'ESG' đọc là /ˌiː.esˈdʒiː/, bắt đầu bằng âm nguyên âm /iː/"),
                    new("negotiated", "a", "unilateral concession on customs tariffs.", "unilateral", "'unilateral' phát âm bắt đầu bằng phụ âm /j/"),
                    new("signed", "an", "SLA guaranteeing ninety-nine percent uptime.", "SLA", "'SLA' đọc là /ˌes.elˈeɪ/, bắt đầu bằng âm nguyên âm /e/")
                ],
                ContentLevel.C1 =>
                [
                    new("became", "an", "heir to a long tradition of public scholarship.", "heir", "'heir' có âm 'h' câm, bắt đầu bằng âm nguyên âm /eə/"),
                    new("identified", "a", "ubiquitous pattern across regional datasets.", "ubiquitous", "'ubiquitous' phát âm bắt đầu bằng phụ âm /j/"),
                    new("deployed", "an", "LLM prototype to summarize legal filings.", "LLM", "'LLM' đọc là /ˌel.elˈem/, bắt đầu bằng âm nguyên âm /e/"),
                    new("delivered", "a", "eulogy honoring the late constitutional scholar.", "eulogy", "'eulogy' phát âm bắt đầu bằng phụ âm /j/"),
                    new("authored", "an", "honest appraisal of the fiscal shortfall.", "honest", "'honest' có âm 'h' câm nên mở đầu bằng âm nguyên âm")
                ],
                ContentLevel.C2 =>
                [
                    new("employed", "a", "euphemism to soften the austerity announcement.", "euphemism", "'euphemism' phát âm bắt đầu bằng phụ âm /j/"),
                    new("championed", "an", "honorable settlement preserving institutional autonomy.", "honorable", "'honorable' có âm 'h' câm nên mở đầu bằng âm nguyên âm"),
                    new("advanced", "a", "universal standard for cross-border auditing.", "universal", "'universal' phát âm bắt đầu bằng phụ âm /j/"),
                    new("reviewed", "an", "SQL schema governing sovereign debt records.", "SQL", "'SQL' đọc theo từng chữ cái bắt đầu bằng âm /e/"),
                    new("proposed", "a", "one-time levy on windfall energy profits.", "one-time", "'one-time' phát âm bắt đầu bằng phụ âm /w/")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            // Strictly avoid 'the' in distractors (validated by P-A_AN)
            return RecipeHelpers.CrossProduct($"AAAN-{level}", subjects, phrases, (subj, p, idx) =>
            {
                string opposite = p.CorrectArt == "a" ? "an" : "a";
                return new GeneratedSeedDraft(
                    $"AAAN-{level}-{idx:00}",
                    $"{subj} {p.Verb} ___ {p.NounPhrase}",
                    $"Chọn 'a' hay 'an' dựa vào âm phát âm đầu tiên: {p.SoundNote}, nên phải dùng '{p.CorrectArt}' thay vì '{opposite}'.",
                    p.CorrectArt,
                    [opposite, "some", "many"]);
            });
        }
    }

    // 13. COUNTABLE_UNCOUNTABLE_QUANTIFIER_ERROR
    private sealed class CountableUncountableQuantifierRecipe : IPatternRecipe
    {
        public string PatternCode => "COUNTABLE_UNCOUNTABLE_QUANTIFIER_ERROR";

        private sealed record QuantifierItem(string Verb, string Correct, string NounRest, string[] Distractors, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            QuantifierItem[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("received", "much", "useful information from the school office.", ["many", "a few"], "'information' là danh từ không đếm được nên dùng 'much'"),
                    new("bought", "many", "fresh apples at the morning market.", ["much", "a little"], "'apples' là danh từ đếm được số nhiều nên dùng 'many'"),
                    new("needs", "a little", "sugar for the afternoon tea.", ["a few", "many"], "'sugar' không đếm được nên dùng 'a little'"),
                    new("has", "a few", "good notebooks on the study desk.", ["a little", "much"], "'notebooks' đếm được số nhiều nên dùng 'a few'"),
                    new("collected", "some", "helpful advice from the teacher.", ["many", "an"], "'advice' không đếm được nên dùng 'some', không dùng 'many' hay 'an'")
                ],
                ContentLevel.A2 =>
                [
                    new("carried", "too much", "luggage onto the small shuttle bus.", ["too many", "a few"], "'luggage' là danh từ không đếm được nên đi với 'too much'"),
                    new("invited", "several", "close friends to the weekend picnic.", ["much", "little"], "'friends' đếm được số nhiều nên dùng 'several'"),
                    new("ordered", "new", "furniture for the bright living room.", ["many furnitures", "a furniture"], "'furniture' không đếm được, không thêm '-s' và không dùng 'a'"),
                    new("saved", "little", "money during the expensive holiday season.", ["few", "many"], "'money' không đếm được nên đi với 'little' thay vì 'few'"),
                    new("brought", "a few", "extra chairs into the meeting room.", ["a little", "much"], "'chairs' đếm được số nhiều nên dùng 'a few'")
                ],
                ContentLevel.B1 =>
                [
                    new("requested", "more", "equipment for the chemistry laboratory.", ["many equipments", "several equipments", "an equipment"], "'equipment' là danh từ không đếm được nên không có dạng số nhiều 'equipments'"),
                    new("gathered", "a great deal of", "customer feedback before the launch.", ["many", "a few", "several"], "'feedback' không đếm được nên đi với 'a great deal of'"),
                    new("reviewed", "few", "applications that met every requirement.", ["little", "much", "an"], "'applications' đếm được số nhiều nên dùng 'few' thay vì 'little'"),
                    new("shared", "valuable", "information about the regional scholarship.", ["many informations", "an information", "several informations"], "'information' không đếm được nên không dùng 'an' hay thêm '-s'"),
                    new("noticed", "many", "practical suggestions in the survey report.", ["much", "a little", "less"], "'suggestions' đếm được số nhiều nên dùng 'many'")
                ],
                ContentLevel.B2 =>
                [
                    new("presented", "compelling", "evidence supporting the new pricing model.", ["many evidences", "an evidence", "several evidences"], "'evidence' không đếm được nên không dùng 'an' hoặc 'evidences'"),
                    new("allocated", "a substantial amount of", "funding toward clean-energy storage.", ["many", "a few", "several"], "'funding' không đếm được nên dùng 'a substantial amount of'"),
                    new("identified", "fewer", "discrepancies than in the previous audit.", ["less", "much", "a little"], "'discrepancies' đếm được số nhiều nên so sánh hơn dùng 'fewer' thay vì 'less'"),
                    new("faced", "less", "resistance from suppliers than initially expected.", ["fewer", "many", "several"], "'resistance' không đếm được nên dùng 'less' thay vì 'fewer'"),
                    new("compiled", "numerous", "case studies from Southeast Asian markets.", ["much", "a little", "less"], "'case studies' đếm được số nhiều nên dùng 'numerous'")
                ],
                ContentLevel.C1 =>
                [
                    new("conducted", "extensive", "research into urban heat-island mitigation.", ["many researches", "a research", "several researches"], "'research' là danh từ không đếm được, không dùng 'a research' hay 'researches'"),
                    new("reported", "little", "progress toward harmonizing cross-border tariffs.", ["few", "many", "several"], "'progress' không đếm được nên đi với 'little' thay vì 'few'"),
                    new("documented", "fewer", "anomalies after recalibrating the sensors.", ["less", "much", "a little"], "'anomalies' đếm được số nhiều nên phải dùng 'fewer'"),
                    new("supplied", "detailed", "guidance on ethical AI procurement.", ["many guidances", "a guidance", "several guidances"], "'guidance' không đếm được nên không dùng 'a' hay thêm '-s'"),
                    new("cited", "a large number of", "empirical studies in the policy brief.", ["a large amount of", "much", "little"], "'studies' đếm được số nhiều nên dùng 'a large number of'")
                ],
                ContentLevel.C2 =>
                [
                    new("marshaled", "considerable", "legislation governing sovereign debt resolution.", ["many legislations", "a legislation", "several legislations"], "'legislation' không đếm được nên không thêm '-s' hay dùng 'a'"),
                    new("detected", "fewer", "irregularities in the restated quarterly filings.", ["less", "much", "a little"], "'irregularities' đếm được số nhiều nên dùng 'fewer' thay vì 'less'"),
                    new("devoted", "a great deal of", "attention to procyclical capital adequacy.", ["many", "a few", "several"], "'attention' không đếm được nên dùng 'a great deal of'"),
                    new("noted", "less", "ambiguity in the revised statutory language.", ["fewer", "many", "several"], "'ambiguity' ở nghĩa khái quát không đếm được nên dùng 'less'"),
                    new("assembled", "a wide array of", "peer-reviewed monographs on monetary history.", ["much", "a little", "less"], "'monographs' đếm được số nhiều nên đi với 'a wide array of'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"QUAN-{level}", subjects, items, (subj, item, idx) =>
                new GeneratedSeedDraft(
                    $"QUAN-{level}-{idx:00}",
                    $"{subj} {item.Verb} ___ {item.NounRest}",
                    $"{item.RuleVi}, do đó đáp án đúng là '{item.Correct}'.",
                    item.Correct,
                    item.Distractors));
        }
    }
}
