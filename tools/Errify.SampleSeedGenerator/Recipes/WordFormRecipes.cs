using Errify.QuestionBank.Domain.Enums;
using Errify.SampleSeedGenerator.Core;
using Errify.SampleSeedGenerator.Lexicon;

namespace Errify.SampleSeedGenerator.Recipes;

public static class WordFormRecipes
{
    public static IReadOnlyList<IPatternRecipe> All() =>
    [
        new WordFormErrorRecipe(),
        new AdverbVsAdjectiveRecipe(),
        new PluralNounEndingMissingRecipe(),
        new PronounCaseOrReferenceRecipe()
    ];

    // 18. WORD_FORM_ERROR
    private sealed class WordFormErrorRecipe : IPatternRecipe
    {
        public string PatternCode => "WORD_FORM_ERROR";

        private sealed record Item(string BeforeBlank, string Correct, string AfterBlank, string[] Distractors, string PosVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("made a very good", "decision", "yesterday.", ["decide", "decisive"], "Sau tính từ 'good' cần danh từ 'decision'"),
                    new("is always very", "helpful", "to new classmates.", ["help", "helpfully"], "Sau động từ to-be và 'very' cần tính từ 'helpful'"),
                    new("speaks with great", "confidence", "in class.", ["confident", "confidently"], "Sau tính từ 'great' cần danh từ 'confidence'"),
                    new("wants to", "improve", "listening skills every day.", ["improvement", "improved"], "Sau 'wants to' cần động từ nguyên mẫu 'improve'"),
                    new("gave a", "clear", "answer to the question.", ["clearly", "clarity"], "Trước danh từ 'answer' cần tính từ 'clear'")
                ],
                ContentLevel.A2 =>
                [
                    new("showed remarkable", "patience", "during the long flight delay.", ["patient", "patiently"], "Sau tính từ 'remarkable' cần danh từ 'patience'"),
                    new("found a", "creative", "way to reuse old glass jars.", ["create", "creation"], "Trước danh từ 'way' cần tính từ 'creative'"),
                    new("received an official", "invitation", "to the school concert.", ["invite", "inviting"], "Sau tính từ 'official' cần danh từ 'invitation'"),
                    new("checked the", "accuracy", "of the grocery receipt carefully.", ["accurate", "accurately"], "Sau mạo từ 'the' cần danh từ 'accuracy'"),
                    new("hopes to", "succeed", "in the upcoming entrance exam.", ["success", "successful"], "Sau 'hopes to' cần động từ nguyên mẫu 'succeed'")
                ],
                ContentLevel.B1 =>
                [
                    new("took full", "responsibility", "for the delayed shipment.", ["responsible", "responsibly", "respond"], "Sau tính từ 'full' cần danh từ 'responsibility'"),
                    new("proposed a", "sustainable", "solution for office recycling.", ["sustain", "sustainability", "sustainably"], "Trước danh từ 'solution' cần tính từ 'sustainable'"),
                    new("worked hard to", "strengthen", "relationships with local partners.", ["strength", "strong", "strongly"], "Sau 'to' chỉ mục đích cần động từ 'strengthen'"),
                    new("expressed sincere", "gratitude", "for the team's weekend effort.", ["grateful", "gratefully", "gratify"], "Sau tính từ 'sincere' cần danh từ 'gratitude'"),
                    new("noticed a", "significant", "drop in customer wait times.", ["significance", "significantly", "signify"], "Trước danh từ 'drop' cần tính từ 'significant'")
                ],
                ContentLevel.B2 =>
                [
                    new("questioned the", "feasibility", "of completing the bridge before winter.", ["feasible", "feasibly", "feast"], "Sau mạo từ 'the' cần danh từ 'feasibility'"),
                    new("adopted a", "pragmatic", "approach to cross-border compliance.", ["pragmatism", "pragmatically", "practice"], "Trước danh từ 'approach' cần tính từ 'pragmatic'"),
                    new("sought to", "diversify", "the firm's regional supply chain.", ["diverse", "diversity", "diversely"], "Sau 'sought to' cần động từ nguyên mẫu 'diversify'"),
                    new("demonstrated impressive", "resilience", "throughout the market downturn.", ["resilient", "resiliently", "resist"], "Sau tính từ 'impressive' cần danh từ 'resilience'"),
                    new("issued a", "comprehensive", "assessment of operational exposure.", ["comprehend", "comprehension", "comprehensively"], "Trước danh từ 'assessment' cần tính từ 'comprehensive'")
                ],
                ContentLevel.C1 =>
                [
                    new("challenged the", "legitimacy", "of the unilateral tariff decree.", ["legitimate", "legitimately", "legislate"], "Sau mạo từ 'the' cần danh từ 'legitimacy'"),
                    new("authored an", "incisive", "critique of legacy subsidy programs.", ["incision", "incisively", "incise"], "Trước danh từ 'critique' cần tính từ 'incisive'"),
                    new("endeavored to", "harmonize", "regulatory standards across member states.", ["harmony", "harmonious", "harmoniously"], "Sau 'endeavored to' cần động từ nguyên mẫu 'harmonize'"),
                    new("highlighted the", "ambiguity", "in the treaty's enforcement clause.", ["ambiguous", "ambiguously", "ambition"], "Sau mạo từ 'the' cần danh từ 'ambiguity'"),
                    new("provided", "empirical", "validation for the macroeconomic model.", ["empiricism", "empirically", "empire"], "Trước danh từ 'validation' cần tính từ 'empirical'")
                ],
                ContentLevel.C2 =>
                [
                    new("scrutinized the", "efficacy", "of countercyclical liquidity injections.", ["efficacious", "efficaciously", "effect"], "Sau mạo từ 'the' cần danh từ 'efficacy'"),
                    new("delivered a", "parsimonious", "account of sovereign debt contagion.", ["parsimony", "parsimoniously", "parse"], "Trước danh từ 'account' cần tính từ 'parsimonious'"),
                    new("strove to", "corroborate", "the archival findings with field data.", ["corroboration", "corroborative", "corroboratively"], "Sau 'strove to' cần động từ nguyên mẫu 'corroborate'"),
                    new("warned against", "complacency", "during prolonged periods of low volatility.", ["complacent", "complacently", "comply"], "Sau giới từ 'against' cần danh từ 'complacency'"),
                    new("advocated", "equitable", "burden-sharing among sovereign creditors.", ["equity", "equitably", "equate"], "Trước danh từ 'burden-sharing' cần tính từ 'equitable'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"WFRM-{level}", subjects, items, (subj, item, idx) =>
                new GeneratedSeedDraft(
                    $"WFRM-{level}-{idx:00}",
                    $"{subj} {item.BeforeBlank} ___ {item.AfterBlank}",
                    $"Xét vị trí ngữ pháp trong câu: {item.PosVi}; các dạng từ loại khác không phù hợp.",
                    item.Correct,
                    item.Distractors));
        }
    }

    // 19. ADVERB_VS_ADJECTIVE_CONFUSION
    private sealed class AdverbVsAdjectiveRecipe : IPatternRecipe
    {
        public string PatternCode => "ADVERB_VS_ADJECTIVE_CONFUSION";

        private sealed record Item(string BeforeBlank, string Correct, string AfterBlank, string[] Distractors, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("drives very", "carefully", "on rainy evenings.", ["careful", "care"], "Bổ nghĩa cho động từ thường 'drives' phải dùng trạng từ 'carefully'"),
                    new("looks very", "happy", "after passing the test.", ["happily", "happiness"], "Sau động từ liên kết 'looks' phải dùng tính từ 'happy'"),
                    new("speaks English", "fluently", "with foreign visitors.", ["fluent", "fluency"], "Bổ nghĩa cho động từ 'speaks' cần trạng từ 'fluently'"),
                    new("feels", "tired", "after the long bicycle ride.", ["tiredly", "tiringly"], "Sau động từ liên kết 'feels' dùng tính từ 'tired'"),
                    new("writes", "neatly", "in every notebook.", ["neat", "neatness"], "Bổ nghĩa cho động từ thường 'writes' cần trạng từ 'neatly'")
                ],
                ContentLevel.A2 =>
                [
                    new("answered the phone", "politely", "even when busy.", ["polite", "politeness"], "Bổ nghĩa cho động từ 'answered' cần trạng từ 'politely'"),
                    new("seemed", "calm", "before the school speech.", ["calmly", "calmness"], "Sau động từ liên kết 'seemed' cần tính từ 'calm'"),
                    new("solved the puzzle", "quickly", "without any hints.", ["quick", "quickness"], "Bổ nghĩa cho động từ thường 'solved' dùng trạng từ 'quickly'"),
                    new("sounds", "confident", "on the radio interview.", ["confidently", "confidence"], "Sau động từ liên kết 'sounds' cần tính từ 'confident'"),
                    new("packed the fragile cups", "safely", "inside the box.", ["safe", "safety"], "Bổ nghĩa cho động từ 'packed' cần trạng từ 'safely'")
                ],
                ContentLevel.B1 =>
                [
                    new("reviewed the budget figures", "thoroughly", "prior to approval.", ["thorough", "thoroughness", "more thorough"], "Bổ nghĩa cho động từ thường 'reviewed' cần trạng từ 'thoroughly'"),
                    new("remained", "optimistic", "despite the tight launch schedule.", ["optimistically", "optimism", "more optimistically"], "Sau động từ liên kết 'remained' cần tính từ 'optimistic'"),
                    new("handled the client dispute", "professionally", "from start to finish.", ["professional", "profession", "professionalism"], "Bổ nghĩa cho động từ 'handled' cần trạng từ 'professionally'"),
                    new("appeared", "skeptical", "when hearing the initial cost estimate.", ["skeptically", "skepticism", "skeptic"], "Sau động từ liên kết 'appeared' cần tính từ 'skeptical'"),
                    new("explained the safety rules", "clearly", "so every intern understood.", ["clear", "clarity", "clearness"], "Bổ nghĩa cho động từ 'explained' cần trạng từ 'clearly'")
                ],
                ContentLevel.B2 =>
                [
                    new("responded", "decisively", "when supply routes were disrupted.", ["decisive", "decision", "decisiveness"], "Bổ nghĩa cho động từ thường 'responded' cần trạng từ 'decisively'"),
                    new("stayed", "resolute", "throughout the contentious board negotiation.", ["resolutely", "resolution", "resolve"], "Sau động từ liên kết 'stayed' dùng tính từ 'resolute'"),
                    new("allocated scarce funds", "prudently", "across all regional divisions.", ["prudent", "prudence", "more prudent"], "Bổ nghĩa cho động từ 'allocated' cần trạng từ 'prudently'"),
                    new("looked", "composed", "while fielding tough analyst questions.", ["composedly", "composure", "compose"], "Sau động từ liên kết 'looked' dùng tính từ 'composed'"),
                    new("monitored latency metrics", "continuously", "during the cloud migration.", ["continuous", "continuity", "continue"], "Bổ nghĩa cho động từ 'monitored' cần trạng từ 'continuously'")
                ],
                ContentLevel.C1 =>
                [
                    new("argued", "persuasively", "for stronger environmental safeguards.", ["persuasive", "persuasion", "persuade"], "Bổ nghĩa cho động từ 'argued' cần trạng từ 'persuasively'"),
                    new("remained", "unwavering", "in defense of academic autonomy.", ["unwaveringly", "waver", "waveringly"], "Sau động từ liên kết 'remained' dùng tính từ 'unwavering'"),
                    new("evaluated the clinical evidence", "impartially", "before issuing recommendations.", ["impartial", "impartiality", "more impartial"], "Bổ nghĩa cho động từ 'evaluated' cần trạng từ 'impartially'"),
                    new("seemed", "reluctant", "to endorse unverified projections.", ["reluctantly", "reluctance", "more reluctantly"], "Sau động từ liên kết 'seemed' dùng tính từ 'reluctant'"),
                    new("documented every procedural lapse", "meticulously", "in the final dossier.", ["meticulous", "meticulousness", "more meticulous"], "Bổ nghĩa cho động từ 'documented' cần trạng từ 'meticulously'")
                ],
                ContentLevel.C2 =>
                [
                    new("intervened", "preemptively", "to contain sovereign bond contagion.", ["preemptive", "preemption", "preempt"], "Bổ nghĩa cho động từ 'intervened' cần trạng từ 'preemptively'"),
                    new("appeared", "circumspect", "regarding rapid monetary normalization.", ["circumspectly", "circumspection", "more circumspectly"], "Sau động từ liên kết 'appeared' dùng tính từ 'circumspect'"),
                    new("reconciled conflicting statutes", "adeptly", "in the appellate ruling.", ["adept", "adeptness", "more adept"], "Bổ nghĩa cho động từ 'reconciled' cần trạng từ 'adeptly'"),
                    new("proved", "instrumental", "in forging the multilateral compromise.", ["instrumentally", "instrument", "instrumentality"], "Sau động từ liên kết 'proved' dùng tính từ 'instrumental'"),
                    new("calibrated capital surcharges", "judiciously", "across systemic lenders.", ["judicious", "judiciousness", "more judicious"], "Bổ nghĩa cho động từ 'calibrated' cần trạng từ 'judiciously'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"ADVJ-{level}", subjects, items, (subj, item, idx) =>
                new GeneratedSeedDraft(
                    $"ADVJ-{level}-{idx:00}",
                    $"{subj} {item.BeforeBlank} ___ {item.AfterBlank}",
                    $"{item.RuleVi}.",
                    item.Correct,
                    item.Distractors));
        }
    }

    // 20. PLURAL_NOUN_ENDING_MISSING
    private sealed class PluralNounEndingMissingRecipe : IPatternRecipe
    {
        public string PatternCode => "PLURAL_NOUN_ENDING_MISSING";

        private sealed record Item(string BeforeBlank, string PluralNoun, string AfterBlank, string[] Distractors, string Cue);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("bought three", "notebooks", "at the stationery store.", ["notebook", "a notebook"], "số từ 'three'"),
                    new("has two younger", "sisters", "in primary school.", ["sister", "a sister"], "số từ 'two'"),
                    new("saw many", "children", "playing in the park.", ["child", "childs"], "lượng từ 'many' (số nhiều bất quy tắc)"),
                    new("ate four sweet", "oranges", "after lunch today.", ["orange", "an orange"], "số từ 'four'"),
                    new("packed five", "shirts", "for the summer trip.", ["shirt", "a shirt"], "số từ 'five'")
                ],
                ContentLevel.A2 =>
                [
                    new("visited several ancient", "temples", "during the trip to Hue.", ["temple", "a temple"], "lượng từ 'several'"),
                    new("borrowed six", "dictionaries", "from the language lab.", ["dictionary", "dictionarys"], "số từ 'six' (đổi -y thành -ies)"),
                    new("washed all the kitchen", "knives", "after dinner.", ["knife", "knifes"], "lượng từ 'all the' (đổi -fe thành -ves)"),
                    new("took twenty", "photos", "of the mountain sunrise.", ["photo", "photoes"], "số từ 'twenty'"),
                    new("met many friendly", "people", "at the neighborhood fair.", ["person", "persons"], "lượng từ 'many' (số nhiều 'people')")
                ],
                ContentLevel.B1 =>
                [
                    new("submitted four detailed", "proposals", "before the deadline.", ["proposal", "a proposal", "proposal's"], "số từ 'four'"),
                    new("conducted interviews with twelve", "applicants", "this week.", ["applicant", "an applicant", "applicant's"], "số từ 'twelve'"),
                    new("identified several recurring", "issues", "in the billing portal.", ["issue", "an issue", "issue's"], "lượng từ 'several'"),
                    new("analyzed dozens of customer", "stories", "from the survey.", ["story", "storys", "a story"], "cụm 'dozens of' (đổi -y thành -ies)"),
                    new("visited three regional", "factories", "to inspect quality.", ["factory", "factorys", "a factory"], "số từ 'three' (đổi -y thành -ies)")
                ],
                ContentLevel.B2 =>
                [
                    new("reviewed multiple independent", "analyses", "before voting.", ["analysis", "analysises", "an analysis"], "lượng từ 'multiple' (số nhiều 'analyses')"),
                    new("outlined five strict", "criteria", "for vendor selection.", ["criterion", "criterions", "a criterion"], "số từ 'five' (số nhiều 'criteria')"),
                    new("resolved numerous logistical", "bottlenecks", "during the peak season.", ["bottleneck", "a bottleneck", "bottleneck's"], "lượng từ 'numerous'"),
                    new("compared quarterly", "subsidiaries", "across Southeast Asia.", ["subsidiary", "subsidiarys", "a subsidiary"], "ngữ cảnh so sánh nhiều công ty con"),
                    new("audited fourteen supply", "contracts", "in the second quarter.", ["contract", "a contract", "contract's"], "số từ 'fourteen'")
                ],
                ContentLevel.C1 =>
                [
                    new("investigated two rare atmospheric", "phenomena", "over the Pacific.", ["phenomenon", "phenomenons", "a phenomenon"], "số từ 'two' (số nhiều 'phenomena')"),
                    new("examined several competing", "hypotheses", "in the monograph.", ["hypothesis", "hypothesises", "a hypothesis"], "lượng từ 'several' (số nhiều 'hypotheses')"),
                    new("reconciled multiple financial", "crises", "in comparative perspective.", ["crisis", "crisises", "a crisis"], "lượng từ 'multiple' (số nhiều 'crises')"),
                    new("cataloged dozens of legal", "precedents", "from appellate courts.", ["precedent", "a precedent", "precedent's"], "cụm 'dozens of'"),
                    new("evaluated various policy", "indices", "published by the institute.", ["index", "indexs", "an index"], "lượng từ 'various' (số nhiều 'indices')")
                ],
                ContentLevel.C2 =>
                [
                    new("compiled three exhaustive", "appendices", "for the tribunal dossier.", ["appendix", "appendixs", "an appendix"], "số từ 'three' (số nhiều 'appendices')"),
                    new("contrasted two competing", "theses", "on monetary sovereignty.", ["thesis", "thesises", "a thesis"], "số từ 'two' (số nhiều 'theses')"),
                    new("documented several structural", "asymmetries", "across customs unions.", ["asymmetry", "asymmetrys", "an asymmetry"], "lượng từ 'several'"),
                    new("reviewed numerous archival", "memoranda", "from the 1970s.", ["memorandum", "memoranda's", "a memorandum"], "lượng từ 'numerous' (số nhiều 'memoranda')"),
                    new("assessed multiple econometric", "matrices", "under stress scenarios.", ["matrix", "matrixs", "a matrix"], "lượng từ 'multiple' (số nhiều 'matrices')")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"PLRN-{level}", subjects, items, (subj, item, idx) =>
                new GeneratedSeedDraft(
                    $"PLRN-{level}-{idx:00}",
                    $"{subj} {item.BeforeBlank} ___ {item.AfterBlank}",
                    $"Sau {item.Cue}, danh từ đếm được phải chia ở dạng số nhiều là '{item.PluralNoun}', không giữ số ít hay thêm đuôi sai quy tắc.",
                    item.PluralNoun,
                    item.Distractors));
        }
    }

    // 21. PRONOUN_CASE_OR_REFERENCE_ERROR
    private sealed class PronounCaseOrReferenceRecipe : IPatternRecipe
    {
        public string PatternCode => "PRONOUN_CASE_OR_REFERENCE_ERROR";

        private sealed record Item(string Template, string Correct, string[] Distractors, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("{S} invited ___ to the birthday dinner last night.", "us", ["we", "our"], "Sau động từ 'invited' cần đại từ tân ngữ 'us', không dùng đại từ chủ ngữ 'we'"),
                    new("{S} thanked ___ for helping carry the heavy box.", "me", ["I", "my"], "Sau động từ 'thanked' cần đại từ tân ngữ 'me'"),
                    new("Between you and ___, {S} is the fastest runner.", "me", ["I", "my"], "Sau giới từ 'between' phải dùng đại từ tân ngữ 'me'"),
                    new("{S} brought a warm coat because ___ forgot one earlier.", "we", ["us", "our"], "Làm chủ ngữ cho động từ 'forgot' cần đại từ chủ ngữ 'we'"),
                    new("{S} lent a spare pen to ___ during the test.", "them", ["they", "their"], "Sau giới từ 'to' phải dùng đại từ tân ngữ 'them'")
                ],
                ContentLevel.A2 =>
                [
                    new("{S} taught ___ how to cook traditional pho last winter.", "us", ["we", "ours"], "Sau động từ 'taught' cần đại từ tân ngữ 'us'"),
                    new("My friends and ___ met {S} outside the cinema.", "I", ["me", "my"], "Làm chủ ngữ của câu cần đại từ chủ ngữ 'I'"),
                    new("{S} shared ___ travel photos with the entire class.", "our", ["us", "we"], "Trước danh từ 'travel photos' cần tính từ sở hữu 'our'"),
                    new("The blue backpack near {S} belongs to ___.", "me", ["I", "my"], "Sau giới từ 'to' trong 'belongs to' phải dùng đại từ tân ngữ 'me'"),
                    new("{S} asked ___ to arrive ten minutes early tomorrow.", "them", ["they", "their"], "Sau động từ 'asked' cần đại từ tân ngữ 'them'")
                ],
                ContentLevel.B1 =>
                [
                    new("{S} reminded ___ that the quarterly report is due Friday.", "us", ["we", "our", "ours"], "Sau động từ 'reminded' cần đại từ tân ngữ 'us'"),
                    new("Neither the interns nor ___ informed {S} about the outage.", "I", ["me", "my", "mine"], "Đứng ở vị trí chủ ngữ cần đại từ chủ ngữ 'I'"),
                    new("{S} praised the volunteers for ___ dedication to the clinic.", "their", ["them", "they", "theirs"], "Trước danh từ 'dedication' cần tính từ sở hữu 'their'"),
                    new("The feedback from {S} encouraged ___ to revise the layout.", "her", ["she", "hers", "herself"], "Sau động từ 'encouraged' cần đại từ tân ngữ 'her'"),
                    new("We prepared the entire exhibition booth by ___ while {S} greeted guests.", "ourselves", ["us", "our", "ourself"], "Nhấn mạnh tự làm với chủ ngữ 'We' dùng đại từ phản thân 'ourselves'")
                ],
                ContentLevel.B2 =>
                [
                    new("{S} briefed the analysts and ___ on the revised audit timeline.", "me", ["I", "my", "mine"], "Sau động từ 'briefed' cần đại từ tân ngữ 'me'"),
                    new("{S} commended the engineers for ___ rapid patch deployment.", "their", ["them", "they", "theirs"], "Trước danh từ 'rapid patch deployment' cần tính từ sở hữu 'their'"),
                    new("Both the legal team and ___ advised {S} to defer the merger.", "we", ["us", "our", "ours"], "Làm chủ ngữ cho động từ 'advised' cần đại từ chủ ngữ 'we'"),
                    new("The decision rests entirely between the board and ___ as {S} noted.", "us", ["we", "our", "ourselves"], "Sau giới từ 'between' bắt buộc dùng đại từ tân ngữ 'us'"),
                    new("The committee members resolved the dispute among ___ before {S} arrived.", "themselves", ["them", "their", "themself"], "Sau 'among' quy chiếu về 'The committee members' dùng đại từ phản thân 'themselves'")
                ],
                ContentLevel.C1 =>
                [
                    new("{S} entrusted the confidential dossier to the envoy and ___.", "me", ["I", "my", "mine"], "Sau giới từ 'to' cần đại từ tân ngữ 'me'"),
                    new("The coalition partners reconciled ___ divergent fiscal priorities after {S} intervened.", "their", ["them", "they", "theirs"], "Trước danh từ 'divergent fiscal priorities' cần tính từ sở hữu 'their'"),
                    new("No one was more surprised than ___ when {S} withdrew the motion.", "I", ["me", "my", "mine"], "Trong cấu trúc so sánh trang trọng 'more surprised than I (was)', đại từ chủ ngữ chuẩn là 'I'"),
                    new("{S} urged the delegates to familiarize ___ with the annex.", "themselves", ["them", "their", "themself"], "Động từ 'familiarize' quy chiếu về 'the delegates' dùng đại từ phản thân 'themselves'"),
                    new("The memorandum from {S} was addressed jointly to the chair and ___.", "her", ["she", "hers", "herself"], "Sau giới từ 'to' cần đại từ tân ngữ 'her'")
                ],
                ContentLevel.C2 =>
                [
                    new("{S} conferred directly with the counsel and ___ prior to the ruling.", "him", ["he", "his", "himself"], "Sau giới từ 'with' phải dùng đại từ tân ngữ 'him'"),
                    new("The signatories committed ___ to binding arbitration after {S} mediated.", "themselves", ["them", "their", "themself"], "Quy chiếu về chủ ngữ số nhiều 'The signatories' cần đại từ phản thân 'themselves'"),
                    new("{S} reminded the central banks of ___ statutory duty to preserve liquidity.", "their", ["them", "they", "theirs"], "Trước danh từ 'statutory duty' cần tính từ sở hữu 'their'"),
                    new("Between the presiding jurist and ___, {S} found no procedural defect.", "us", ["we", "our", "ours"], "Sau giới từ 'between' bắt buộc dùng đại từ tân ngữ 'us'"),
                    new("The arbitrators congratulated ___ on the settlement that {S} brokered.", "her", ["she", "hers", "herself"], "Sau động từ 'congratulated' cần đại từ tân ngữ 'her'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"PRON-{level}", subjects, items, (subj, item, idx) =>
                new GeneratedSeedDraft(
                    $"PRON-{level}-{idx:00}",
                    item.Template.Replace("{S}", subj, StringComparison.Ordinal),
                    $"{item.RuleVi}; vì vậy đáp án đúng là '{item.Correct}'.",
                    item.Correct,
                    item.Distractors));
        }
    }
}
