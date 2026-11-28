using Errify.QuestionBank.Domain.Enums;
using Errify.SampleSeedGenerator.Core;
using Errify.SampleSeedGenerator.Lexicon;

namespace Errify.SampleSeedGenerator.Recipes;

public static class VerbTensesRecipes
{
    public static IReadOnlyList<IPatternRecipe> All() =>
    [
        new PerfectVsPastSimpleRecipe(),
        new PastTenseMissingEdRecipe(),
        new IrregularPastFormRecipe(),
        new ContinuousStativeVerbRecipe(),
        new FutureWillVsGoingToRecipe()
    ];

    // 1. PERFECT_VS_PAST_SIMPLE
    private sealed class PerfectVsPastSimpleRecipe : IPatternRecipe
    {
        public string PatternCode => "PERFECT_VS_PAST_SIMPLE";

        private sealed record Predicate(string Rest, string Correct, string[] Distractors, string Cue, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Predicate[] predicates = level switch
            {
                ContentLevel.A1 =>
                [
                    new("in Hanoi since 2021.", "has lived", ["lived", "lives"], "'since 2021'", "chỉ hành động bắt đầu trong quá khứ và kéo dài đến hiện tại nên dùng hiện tại hoàn thành"),
                    new("that film yesterday evening.", "watched", ["has watched", "watches"], "'yesterday evening'", "là mốc thời gian xác định đã kết thúc nên dùng quá khứ đơn"),
                    new("three cups of tea so far today.", "has drunk", ["drank", "drinks"], "'so far today'", "chỉ kết quả tính đến hiện tại nên dùng hiện tại hoàn thành"),
                    new("a new bicycle last Sunday.", "bought", ["has bought", "buys"], "'last Sunday'", "là mốc quá khứ xác định nên bắt buộc dùng quá khứ đơn"),
                    new("to Da Nang twice this year.", "has traveled", ["traveled", "travels"], "'twice this year'", "diễn tả trải nghiệm trong khoảng thời gian chưa kết thúc nên dùng hiện tại hoàn thành")
                ],
                ContentLevel.A2 =>
                [
                    new("the report before dinner last night.", "finished", ["has finished", "finishes"], "'last night'", "là mốc thời gian đã chấm dứt hoàn toàn nên dùng quá khứ đơn"),
                    new("Japanese for nearly three years now.", "has studied", ["studied", "studies"], "'for nearly three years now'", "chỉ quá trình kéo dài đến hiện tại nên dùng hiện tại hoàn thành"),
                    new("a message to the manager an hour ago.", "sent", ["has sent", "sends"], "'an hour ago'", "có 'ago' chỉ mốc quá khứ cụ thể nên dùng quá khứ đơn"),
                    new("already ___ the tickets for our trip.".Replace("already ___ ", ""), "has already booked", ["already booked", "already books"], "'already' không có mốc quá khứ cụ thể", "nhấn mạnh hành động vừa hoàn thành có kết quả hiện tại nên dùng hiện tại hoàn thành"),
                    new("at that bookstore from 2019 to 2022.", "worked", ["has worked", "works"], "'from 2019 to 2022'", "là khoảng thời gian đã kết thúc trong quá khứ nên dùng quá khứ đơn")
                ],
                ContentLevel.B1 =>
                [
                    new("five regional conferences since joining the company.", "has attended", ["attended", "attends", "was attending"], "'since joining the company'", "chỉ trải nghiệm kéo dài từ mốc quá khứ đến hiện tại nên dùng hiện tại hoàn thành"),
                    new("the revised budget proposal at yesterday's meeting.", "presented", ["has presented", "presents", "had presented"], "'at yesterday's meeting'", "là mốc thời gian xác định trong quá khứ nên dùng quá khứ đơn"),
                    new("remarkable progress on the mobile app over the past month.", "has made", ["made", "makes", "was making"], "'over the past month'", "chỉ khoảng thời gian kéo dài tới hiện tại nên dùng hiện tại hoàn thành"),
                    new("two international clients during the trade fair in 2023.", "met", ["has met", "meets", "is meeting"], "'in 2023'", "chỉ năm đã qua trong quá khứ nên dùng quá khứ đơn"),
                    new("never ___ such a detailed schedule before.".Replace("never ___ ", ""), "has never seen", ["never saw", "never sees", "is never seeing"], "'never ... before'", "diễn tả trải nghiệm tính đến hiện tại nên dùng hiện tại hoàn thành")
                ],
                ContentLevel.B2 =>
                [
                    new("four cross-border audits since taking office in 2021.", "has overseen", ["oversaw", "oversees", "was overseeing"], "'since taking office in 2021'", "diễn tả chuỗi thành tích tính từ mốc quá khứ đến hiện tại nên dùng hiện tại hoàn thành"),
                    new("a comprehensive risk assessment immediately after the 2022 merger.", "conducted", ["has conducted", "conducts", "is conducting"], "'after the 2022 merger'", "gắn với sự kiện lịch sử đã kết thúc nên dùng quá khứ đơn"),
                    new("substantial funding for green logistics throughout this decade.", "has secured", ["secured", "secures", "was securing"], "'throughout this decade'", "chỉ giai đoạn vẫn đang tiếp diễn nên dùng hiện tại hoàn thành"),
                    new("the keynote address at the annual summit last November.", "delivered", ["has delivered", "delivers", "is delivering"], "'last November'", "là mốc thời gian quá khứ xác định nên dùng quá khứ đơn"),
                    new("the supply chain model several times in recent months.", "has refined", ["refined", "refines", "was refining"], "'in recent months'", "chỉ khoảng thời gian gần đây kéo dài tới hiện tại nên dùng hiện tại hoàn thành")
                ],
                ContentLevel.C1 =>
                [
                    new("unprecedented transparency across municipal procurement since the reform began.", "has championed", ["championed", "champions", "was championing"], "'since the reform began'", "chỉ quá trình liên tục từ mốc cải cách đến hiện tại nên dùng hiện tại hoàn thành"),
                    new("a landmark dissenting memorandum during the 2019 parliamentary inquiry.", "authored", ["has authored", "authors", "is authoring"], "'during the 2019 parliamentary inquiry'", "gắn với sự kiện xác định trong quá khứ nên dùng quá khứ đơn"),
                    new("numerous bilateral accords over the course of the current administration.", "has negotiated", ["negotiated", "negotiates", "was negotiating"], "'over the course of the current administration'", "nhiệm kỳ vẫn đang tiếp diễn nên dùng hiện tại hoàn thành"),
                    new("empirical evidence contradicting the earlier forecast in March 2024.", "published", ["has published", "publishes", "is publishing"], "'in March 2024'", "là mốc thời gian cụ thể đã qua nên dùng quá khứ đơn"),
                    new("persistent structural bottlenecks in regional trade for over a decade.", "has documented", ["documented", "documents", "was documenting"], "'for over a decade'", "nhấn mạnh quá trình kéo dài đến hiện tại nên dùng hiện tại hoàn thành")
                ],
                ContentLevel.C2 =>
                [
                    new("the prevailing orthodoxy on sovereign liquidity ever since the crisis erupted.", "has challenged", ["challenged", "challenges", "was challenging"], "'ever since the crisis erupted'", "diễn tả lập trường xuyên suốt đến hiện tại nên dùng hiện tại hoàn thành"),
                    new("an incisive monograph on comparative federalism back in 2017.", "released", ["has released", "releases", "is releasing"], "'back in 2017'", "là thời điểm quá khứ cụ thể nên dùng quá khứ đơn"),
                    new("extraordinary restraint in monetary tightening throughout the current cycle.", "has exercised", ["exercised", "exercises", "was exercising"], "'throughout the current cycle'", "chu kỳ hiện tại chưa kết thúc nên dùng hiện tại hoàn thành"),
                    new("the pivotal framework treaty at the Geneva symposium last autumn.", "ratified", ["has ratified", "ratifies", "is ratifying"], "'last autumn'", "là mốc thời gian xác định đã kết thúc nên dùng quá khứ đơn"),
                    new("compelling longitudinal datasets across three continents in recent years.", "has compiled", ["compiled", "compiles", "was compiling"], "'in recent years'", "chỉ khoảng thời gian kéo dài tới hiện tại nên dùng hiện tại hoàn thành")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"PVPS-{level}", subjects, predicates, (subj, pred, idx) =>
                new GeneratedSeedDraft(
                    $"PVPS-{level}-{idx:00}",
                    $"{subj} ___ {pred.Rest}",
                    $"Dấu hiệu {pred.Cue} {pred.RuleVi}, do đó với chủ ngữ '{subj}' cần chọn '{pred.Correct}'.",
                    pred.Correct,
                    pred.Distractors));
        }
    }

    // 2. PAST_TENSE_MISSING_ED
    private sealed class PastTenseMissingEdRecipe : IPatternRecipe
    {
        public string PatternCode => "PAST_TENSE_MISSING_ED";

        private sealed record Predicate(string Rest, string PastEd, string BaseVerb, string IngVerb, string ThirdS, string Cue);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Predicate[] predicates = level switch
            {
                ContentLevel.A1 =>
                [
                    new("the kitchen floor yesterday morning.", "cleaned", "clean", "cleaning", "cleans", "'yesterday morning'"),
                    new("to school in the rain last Monday.", "walked", "walk", "walking", "walks", "'last Monday'"),
                    new("a funny cartoon after dinner last night.", "watched", "watch", "watching", "watches", "'last night'"),
                    new("her friend with the homework two days ago.", "helped", "help", "helping", "helps", "'two days ago'"),
                    new("badminton at the park last weekend.", "played", "play", "playing", "plays", "'last weekend'")
                ],
                ContentLevel.A2 =>
                [
                    new("all the luggage before leaving the hotel yesterday.", "packed", "pack", "packing", "packs", "'yesterday'"),
                    new("the museum in Hue during the summer holiday in 2023.", "visited", "visit", "visiting", "visits", "'in 2023'"),
                    new("for the airport bus for twenty minutes last Friday.", "waited", "wait", "waiting", "waits", "'last Friday'"),
                    new("a quiet table near the window an hour ago.", "booked", "book", "booking", "books", "'an hour ago'"),
                    new("to move to a brighter apartment last month.", "decided", "decide", "deciding", "decides", "'last month'")
                ],
                ContentLevel.B1 =>
                [
                    new("the technical issue carefully during yesterday's workshop.", "explained", "explain", "explaining", "explains", "'during yesterday's workshop'"),
                    new("every section of the safety manual before the audit last week.", "checked", "check", "checking", "checks", "'last week'"),
                    new("the delivery schedule immediately after the storm ended.", "adjusted", "adjust", "adjusting", "adjusts", "'after the storm ended'"),
                    new("more than forty applicants before selecting a finalist in May.", "interviewed", "interview", "interviewing", "interviews", "'in May'"),
                    new("a practical solution when the main server failed last night.", "suggested", "suggest", "suggesting", "suggests", "'last night'")
                ],
                ContentLevel.B2 =>
                [
                    new("the quarterly revenue forecast following the board meeting yesterday.", "revised", "revise", "revising", "revises", "'yesterday'"),
                    new("a detailed contingency plan ahead of the 2023 transition.", "drafted", "draft", "drafting", "drafts", "'ahead of the 2023 transition'"),
                    new("the supplier's compliance certificate before approving payment last Tuesday.", "verified", "verify", "verifying", "verifies", "'last Tuesday'"),
                    new("significant operational bottlenecks during the pilot phase in 2022.", "identified", "identify", "identifying", "identifies", "'in 2022'"),
                    new("three cross-functional teams throughout the merger last autumn.", "coordinated", "coordinate", "coordinating", "coordinates", "'last autumn'")
                ],
                ContentLevel.C1 =>
                [
                    new("the methodological flaws in the preliminary study at last week's colloquium.", "scrutinized", "scrutinize", "scrutinizing", "scrutinizes", "'at last week's colloquium'"),
                    new("an equitable framework for carbon accounting during the 2023 summit.", "advocated", "advocate", "advocating", "advocates", "'during the 2023 summit'"),
                    new("the disputed clauses after lengthy negotiations concluded yesterday.", "amended", "amend", "amending", "amends", "'yesterday'"),
                    new("competing stakeholder interests throughout the hearings in 2021.", "reconciled", "reconcile", "reconciling", "reconciles", "'in 2021'"),
                    new("the empirical findings with archival records before publication last spring.", "corroborated", "corroborate", "corroborating", "corroborates", "'last spring'")
                ],
                ContentLevel.C2 =>
                [
                    new("the statutory ambiguity in a landmark opinion delivered in 2020.", "elucidated", "elucidate", "elucidating", "elucidates", "'in 2020'"),
                    new("the fiscal stimulus package shortly before the recession deepened in 2022.", "calibrated", "calibrate", "calibrating", "calibrates", "'in 2022'"),
                    new("longstanding doctrinal tensions at the symposium last November.", "synthesized", "synthesize", "synthesizing", "synthesizes", "'last November'"),
                    new("systemic vulnerabilities across sovereign bond markets during the 2023 review.", "diagnosed", "diagnose", "diagnosing", "diagnoses", "'during the 2023 review'"),
                    new("the antiquated regulatory rubric after parliament adjourned last winter.", "overhauled", "overhaul", "overhauling", "overhauls", "'last winter'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"PTED-{level}", subjects, predicates, (subj, p, idx) =>
                new GeneratedSeedDraft(
                    $"PTED-{level}-{idx:00}",
                    $"{subj} ___ {p.Rest}",
                    $"Cụm thời gian {p.Cue} chỉ sự việc đã kết thúc trong quá khứ, cần chia động từ có quy tắc ở quá khứ đơn bằng cách thêm '-ed' thành '{p.PastEd}' thay vì giữ nguyên mẫu '{p.BaseVerb}'.",
                    p.PastEd,
                    [p.BaseVerb, p.IngVerb, p.ThirdS]));
        }
    }

    // 3. IRREGULAR_PAST_FORM_ERROR
    private sealed class IrregularPastFormRecipe : IPatternRecipe
    {
        public string PatternCode => "IRREGULAR_PAST_FORM_ERROR";

        private sealed record Predicate(string Rest, string CorrectV2, string FakeEd, string BaseVerb, string WrongForm, string Cue);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Predicate[] predicates = level switch
            {
                ContentLevel.A1 =>
                [
                    new("to the night market with friends yesterday.", "went", "goed", "go", "going", "'yesterday'"),
                    new("a short postcard from Hoi An last week.", "wrote", "writed", "write", "written", "'last week'"),
                    new("fresh pho for breakfast this morning.", "ate", "eated", "eat", "eaten", "'this morning'"),
                    new("a new umbrella at the corner shop last night.", "bought", "buyed", "buy", "buying", "'last night'"),
                    new("the early bus to the city center yesterday.", "took", "taked", "take", "taken", "'yesterday'")
                ],
                ContentLevel.A2 =>
                [
                    new("a famous singer at the train station last Saturday.", "saw", "seed", "see", "seen", "'last Saturday'"),
                    new("the car keys on the kitchen counter an hour ago.", "found", "finded", "find", "finding", "'an hour ago'"),
                    new("English fluently during the school exchange in 2023.", "spoke", "speaked", "speak", "spoken", "'in 2023'"),
                    new("a warm sweater to the mountain trip last winter.", "wore", "weared", "wear", "worn", "'last winter'"),
                    new("an old friend outside the cinema two days ago.", "met", "meeted", "meet", "meeting", "'two days ago'")
                ],
                ContentLevel.B1 =>
                [
                    new("the most practical route to avoid downtown traffic yesterday.", "chose", "choosed", "choose", "chosen", "'yesterday'"),
                    new("a clear blueprint for the community center last spring.", "drew", "drawed", "draw", "drawn", "'last spring'"),
                    new("the team through a challenging product launch in 2023.", "led", "leaded", "lead", "leading", "'in 2023'"),
                    new("three hours preparing the presentation slides last night.", "spent", "spended", "spend", "spending", "'last night'"),
                    new("the new marketing campaign immediately after the holiday.", "began", "beginned", "begin", "begun", "'after the holiday'")
                ],
                ContentLevel.B2 =>
                [
                    new("the entire software architecture from scratch in 2022.", "built", "builded", "build", "building", "'in 2022'"),
                    new("the sudden shift in consumer demand long before competitors did.", "foresaw", "foreseed", "foresee", "foreseen", "'before competitors did'"),
                    new("the confidential contract in a secure vault last Tuesday.", "kept", "keeped", "keep", "keeping", "'last Tuesday'"),
                    new("to Tokyo for the annual investors' briefing last month.", "flew", "flied", "fly", "flown", "'last month'"),
                    new("an ambitious feasibility study during the second quarter of 2023.", "undertook", "undertaked", "undertake", "undertaken", "'in 2023'")
                ],
                ContentLevel.C1 =>
                [
                    new("the original motion after reviewing the legal objections yesterday.", "withdrew", "withdrawed", "withdraw", "withdrawn", "'yesterday'"),
                    new("immense political pressure throughout the 2021 inquiry.", "withstood", "withstanded", "withstand", "withstanding", "'throughout the 2021 inquiry'"),
                    new("the appellate ruling despite vocal criticism from industry groups.", "upheld", "upholded", "uphold", "upholding", "'despite vocal criticism'"),
                    new("a rigorous external evaluation before publishing the report in 2023.", "underwent", "undergoed", "undergo", "undergone", "'in 2023'"),
                    new("deep-seated institutional resistance during the 2020 restructuring.", "overcame", "overcomed", "overcome", "overcoming", "'in 2020'")
                ],
                ContentLevel.C2 =>
                [
                    new("the unauthorized disclosure of sovereign stress-test data in 2022.", "forbade", "forbidded", "forbid", "forbidden", "'in 2022'"),
                    new("an oath of strict neutrality prior to chairing the tribunal in 2021.", "swore", "sweared", "swear", "sworn", "'in 2021'"),
                    new("a decisive blow to speculative arbitrage during the 2023 intervention.", "struck", "striked", "strike", "striking", "'in 2023'"),
                    new("from the obscurity of regional practice to international prominence in 2019.", "rose", "rised", "rise", "risen", "'in 2019'"),
                    new("the empirical evidence into sharp relief at the plenary session last May.", "brought", "bringed", "bring", "bringing", "'last May'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"IRRG-{level}", subjects, predicates, (subj, p, idx) =>
                new GeneratedSeedDraft(
                    $"IRRG-{level}-{idx:00}",
                    $"{subj} ___ {p.Rest}",
                    $"Dấu hiệu {p.Cue} yêu cầu thì quá khứ đơn; '{p.BaseVerb}' là động từ bất quy tắc nên dạng V2 đúng là '{p.CorrectV2}', không thêm '-ed' thành '{p.FakeEd}'.",
                    p.CorrectV2,
                    [p.FakeEd, p.BaseVerb, p.WrongForm]));
        }
    }

    // 4. CONTINUOUS_STATIVE_VERB_MISUSE
    private sealed class ContinuousStativeVerbRecipe : IPatternRecipe
    {
        public string PatternCode => "CONTINUOUS_STATIVE_VERB_MISUSE";

        private sealed record Predicate(string Rest, string Correct, string WrongIng, string Wrong2, string Wrong3, string StativeVerb);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Predicate[] predicates = level switch
            {
                ContentLevel.A1 =>
                [
                    new("the answer to this math question right now.", "knows", "is knowing", "knowing", "know", "know"),
                    new("fresh mango juice very much.", "likes", "is liking", "liking", "like", "like"),
                    new("a small blue notebook in that bag.", "has", "is having", "having", "have", "have"),
                    new("a quiet room to read this evening.", "wants", "is wanting", "wanting", "want", "want"),
                    new("everyone's name in the new class.", "remembers", "is remembering", "remembering", "remember", "remember")
                ],
                ContentLevel.A2 =>
                [
                    new("that honesty is always the best policy.", "believes", "is believing", "believing", "believe", "believe"),
                    new("two small coffee shops near the riverside.", "owns", "is owning", "owning", "own", "own"),
                    new("the main point of the teacher's explanation clearly.", "understands", "is understanding", "understanding", "understand", "understand"),
                    new("green tea to sweet soft drinks at lunch.", "prefers", "is preferring", "preferring", "prefer", "prefer"),
                    new("a reliable laptop for the online course.", "needs", "is needing", "needing", "need", "need")
                ],
                ContentLevel.B1 =>
                [
                    new("that the current schedule will save the team valuable time.", "believes", "is believing", "was believing", "believe", "believe"),
                    new("to a national association of renewable energy engineers.", "belongs", "is belonging", "was belonging", "belong", "belong"),
                    new("calm and confident even under tight project deadlines.", "seems", "is seeming", "was seeming", "seem", "seem"),
                    new("the importance of clear communication across departments.", "recognizes", "is recognizing", "was recognizing", "recognize", "recognize"),
                    new("a substantial collection of rare Vietnamese maps.", "possesses", "is possessing", "was possessing", "possess", "possess")
                ],
                ContentLevel.B2 =>
                [
                    new("whether the proposed tariff will stabilize domestic prices.", "doubts", "is doubting", "was doubting", "doubt", "doubt"),
                    new("a deep appreciation for evidence-based urban planning.", "holds", "is holding", "was holding", "hold", "hold"),
                    new("the long-term impact of automation on entry-level roles.", "understands", "is understanding", "was understanding", "understand", "understand"),
                    new("more conservative fiscal policies over short-term subsidies.", "favors", "is favoring", "was favoring", "favor", "favor"),
                    new("the precise statistical assumptions behind that model.", "knows", "is knowing", "was knowing", "know", "know")
                ],
                ContentLevel.C1 =>
                [
                    new("the ethical merits of deploying unverified algorithms in healthcare.", "doubts", "is doubting", "has been doubting", "doubt", "doubt"),
                    new("unwavering confidence in the independence of the judiciary.", "retains", "is retaining", "has been retaining", "retain", "retain"),
                    new("exclusive intellectual property rights over the diagnostic assay.", "owns", "is owning", "was owning", "own", "own"),
                    new("the subtle distinction between correlation and causal inference.", "appreciates", "is appreciating", "was appreciating", "appreciate", "appreciate"),
                    new("a remarkably nuanced grasp of multilateral trade law.", "possesses", "is possessing", "was possessing", "possess", "possess")
                ],
                ContentLevel.C2 =>
                [
                    new("the methodological premise underlying the central bank's projection.", "distrusts", "is distrusting", "was distrusting", "distrust", "distrust"),
                    new("a comprehensive mastery of comparative constitutional jurisprudence.", "possesses", "is possessing", "was possessing", "possess", "possess"),
                    new("that institutional credibility cannot be rebuilt overnight.", "recognizes", "is recognizing", "was recognizing", "recognize", "recognize"),
                    new("profound skepticism toward unhedged sovereign debt instruments.", "harbors", "is harboring", "was harboring", "harbor", "harbor"),
                    new("that the treaty's silence on enforcement is deliberate.", "believes", "is believing", "was believing", "believe", "believe")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"STAT-{level}", subjects, predicates, (subj, p, idx) =>
                new GeneratedSeedDraft(
                    $"STAT-{level}-{idx:00}",
                    $"{subj} ___ {p.Rest}",
                    $"Động từ '{p.StativeVerb}' là động từ trạng thái (stative verb) nên không chia thì tiếp diễn ('{p.WrongIng}'); ở hiện tại đơn với chủ ngữ số ít '{subj}', đáp án đúng là '{p.Correct}'.",
                    p.Correct,
                    [p.WrongIng, p.Wrong2, p.Wrong3]));
        }
    }

    // 5. FUTURE_WILL_VS_GOING_TO_ERROR
    private sealed class FutureWillVsGoingToRecipe : IPatternRecipe
    {
        public string PatternCode => "FUTURE_WILL_VS_GOING_TO_ERROR";

        private sealed record Predicate(string Rest, string Correct, string[] Distractors, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Predicate[] predicates = level switch
            {
                ContentLevel.A1 =>
                [
                    new("us at the bus stop tomorrow morning.", "will meet", ["will meets", "will to meet"], "Sau 'will' phải dùng động từ nguyên mẫu không 'to', nên chọn 'will meet'"),
                    new("a new notebook after class today.", "is going to buy", ["going to buy", "is going buy"], "Cấu trúc 'be going to + V' cần đủ 'is' và 'to', nên chọn 'is going to buy'"),
                    new("the email right after lunch.", "will send", ["will sending", "will sent"], "Sau 'will' chỉ dùng động từ nguyên mẫu 'send', không dùng V-ing hay V2"),
                    new("grandparents in Hue next Sunday.", "is going to visit", ["is going to visits", "going to visit"], "Cấu trúc dự định tương lai 'is going to + V nguyên mẫu' cho ra 'is going to visit'"),
                    new("home before six o'clock tonight.", "will arrive", ["will arrives", "will arriving"], "Động từ sau 'will' luôn giữ nguyên mẫu không chia '-s' hay '-ing'")
                ],
                ContentLevel.A2 =>
                [
                    new("a cooking class next Saturday afternoon.", "is going to join", ["going to join", "is going join"], "Cấu trúc kế hoạch tương lai phải có đủ 'is going to' trước động từ nguyên mẫu 'join'"),
                    new("you carry those heavy boxes to the car.", "will help", ["will helps", "will to help"], "Lời đề nghị giúp đỡ tức thời dùng 'will + V nguyên mẫu' là 'will help'"),
                    new("the dentist at three o'clock tomorrow.", "is going to see", ["is going to sees", "going to see"], "Lịch hẹn đã lên kế hoạch dùng 'is going to + V nguyên mẫu' là 'is going to see'"),
                    new("back with the final price in ten minutes.", "will call", ["will calling", "will called"], "Sau 'will' bắt buộc dùng động từ nguyên mẫu 'call'"),
                    new("a quiet weekend by the beach next month.", "is going to spend", ["is going spending", "going to spend"], "Sau 'is going to' phải là động từ nguyên mẫu 'spend'")
                ],
                ContentLevel.B1 =>
                [
                    new("the updated contract to all partners before Friday.", "will distribute", ["will distributes", "will to distribute", "will distributing"], "Sau trợ động từ tương lai 'will' phải là động từ nguyên mẫu 'distribute'"),
                    new("a training workshop for new staff next quarter.", "is going to organize", ["going to organize", "is going organize", "is going to organizes"], "Kế hoạch đã định dùng đủ cấu trúc 'is going to + V nguyên mẫu' là 'is going to organize'"),
                    new("the client's concerns during tomorrow's briefing.", "will address", ["will addressed", "will addressing", "will to address"], "Sau 'will' luôn dùng động từ nguyên mẫu không chia, do đó chọn 'will address'"),
                    new("to the branch office in Da Nang next spring.", "is going to relocate", ["going to relocate", "is going to relocating", "is going relocate"], "Cấu trúc 'is going to + V nguyên mẫu' yêu cầu đủ 'is' và 'to'"),
                    new("a summary of the survey findings by Monday.", "will prepare", ["will prepares", "will preparing", "will prepared"], "Không chia '-s', '-ing' hay '-ed' sau 'will', nên chọn 'will prepare'")
                ],
                ContentLevel.B2 =>
                [
                    new("the phased migration plan at next Tuesday's steering committee.", "will unveil", ["will unveils", "will unveiling", "will to unveil"], "Sau 'will' chỉ dùng động từ nguyên mẫu không 'to', nên chọn 'will unveil'"),
                    new("a pilot audit across three regional warehouses next month.", "is going to launch", ["going to launch", "is going launch", "is going to launching"], "Dự định đã chuẩn bị sẵn dùng đủ 'is going to + V nguyên mẫu' là 'is going to launch'"),
                    new("additional resources if the deadline moves forward.", "will allocate", ["will allocates", "will allocated", "will to allocate"], "Động từ đứng sau 'will' phải giữ ở dạng nguyên mẫu 'allocate'"),
                    new("a dedicated task force to streamline compliance next quarter.", "is going to establish", ["going to establish", "is going to establishes", "is going establish"], "Cấu trúc 'be going to' cần đầy đủ trợ động từ 'is' và nguyên mẫu 'establish'"),
                    new("the revised forecast once the raw figures arrive.", "will publish", ["will publishing", "will publishes", "will published"], "Sau 'will' không chia thì hay thêm hậu tố, chọn 'will publish'")
                ],
                ContentLevel.C1 =>
                [
                    new("a comprehensive white paper on grid resilience next autumn.", "will release", ["will releases", "will releasing", "will to release"], "Sau 'will' luôn là động từ nguyên mẫu 'release', không thêm '-s' hay 'to'"),
                    new("an independent review panel before the treaty takes effect.", "is going to convene", ["going to convene", "is going convene", "is going to convenes"], "Cấu trúc 'is going to + V nguyên mẫu' yêu cầu đủ 'is' và 'to'"),
                    new("formal testimony before the parliamentary subcommittee next week.", "will deliver", ["will delivers", "will delivered", "will delivering"], "Sau 'will' bắt buộc dùng động từ nguyên mẫu 'deliver'"),
                    new("the draft directive to incorporate stakeholder feedback.", "is going to amend", ["going to amend", "is going to amending", "is going amend"], "Sau 'is going to' phải là động từ nguyên mẫu 'amend'"),
                    new("the cross-border protocol once all signatories approve.", "will ratify", ["will ratifies", "will ratifying", "will ratified"], "Không chia động từ sau 'will', do đó đáp án đúng là 'will ratify'")
                ],
                ContentLevel.C2 =>
                [
                    new("a calibrated liquidity backstop should volatility intensify.", "will deploy", ["will deploys", "will deploying", "will to deploy"], "Sau trợ động từ 'will' bắt buộc dùng động từ nguyên mẫu 'deploy'"),
                    new("the inaugural symposium on algorithmic accountability next spring.", "is going to chair", ["going to chair", "is going chair", "is going to chairs"], "Kế hoạch đã ấn định dùng cấu trúc đầy đủ 'is going to chair'"),
                    new("the statutory interpretation in a written opinion next month.", "will clarify", ["will clarifies", "will clarified", "will clarifying"], "Sau 'will' phải giữ nguyên mẫu 'clarify'"),
                    new("a longitudinal cohort study across six European capitals.", "is going to spearhead", ["going to spearhead", "is going to spearheading", "is going spearhead"], "Cấu trúc 'is going to + V nguyên mẫu' cho ra 'is going to spearhead'"),
                    new("revised prudential benchmarks ahead of the upcoming fiscal year.", "will promulgate", ["will promulgates", "will promulgating", "will promulgated"], "Động từ sau 'will' không chia hậu tố nên chọn 'will promulgate'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"FUTR-{level}", subjects, predicates, (subj, p, idx) =>
                new GeneratedSeedDraft(
                    $"FUTR-{level}-{idx:00}",
                    $"{subj} ___ {p.Rest}",
                    $"Với chủ ngữ số ít '{subj}' ở thì tương lai: {p.RuleVi}; vì vậy đáp án đúng là '{p.Correct}'.",
                    p.Correct,
                    p.Distractors));
        }
    }
}
