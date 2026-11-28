using Errify.QuestionBank.Domain.Enums;
using Errify.SampleSeedGenerator.Core;
using Errify.SampleSeedGenerator.Lexicon;

namespace Errify.SampleSeedGenerator.Recipes;

public static class ModifiersRecipes
{
    public static IReadOnlyList<IPatternRecipe> All() =>
    [
        new EdIngAdjectiveRecipe(),
        new ComparativeDoubleMarkingRecipe(),
        new PossessiveApostropheRecipe()
    ];

    // 22. ED_ING_ADJECTIVE_CONFUSION
    private sealed class EdIngAdjectiveRecipe : IPatternRecipe
    {
        public string PatternCode => "ED_ING_ADJECTIVE_CONFUSION";

        private sealed record Item(string Template, string Correct, string Opposite, string Extra1, string Extra2, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("{S} felt very ___ after the long walk home.", "tired", "tiring", "tire", "tires", "Mô tả cảm giác của chủ thể '{S}' nên dùng tính từ đuôi '-ed' là 'tired'"),
                    new("{S} thought the cartoon was really ___.", "exciting", "excited", "excite", "excites", "Mô tả tính chất gây hứng thú của bộ phim nên dùng tính từ đuôi '-ing' là 'exciting'"),
                    new("{S} is ___ in learning English songs.", "interested", "interesting", "interest", "interests", "Diễn tả cảm xúc thích thú của người học nên dùng '-ed' là 'interested'"),
                    new("{S} said the math lesson was quite ___ today.", "boring", "bored", "bore", "bores", "Mô tả đặc điểm gây chán của bài học nên dùng '-ing' là 'boring'"),
                    new("{S} was ___ by the loud thunder last night.", "frightened", "frightening", "frighten", "frightens", "Diễn tả cảm giác sợ hãi của chủ thể nên dùng '-ed' là 'frightened'")
                ],
                ContentLevel.A2 =>
                [
                    new("{S} was ___ to win first prize in the quiz.", "surprised", "surprising", "surprise", "surprises", "Chỉ cảm xúc bất ngờ của người nhận giải nên dùng '-ed' là 'surprised'"),
                    new("{S} read an ___ travel blog about Da Lat.", "interesting", "interested", "interest", "interests", "Mô tả tính chất hấp dẫn của bài blog nên dùng '-ing' là 'interesting'"),
                    new("{S} looked ___ because the map had no street names.", "confused", "confusing", "confuse", "confuses", "Chỉ trạng thái bối rối của chủ thể nên dùng '-ed' là 'confused'"),
                    new("{S} found the mountain hike both challenging and ___.", "exhausting", "exhausted", "exhaust", "exhausts", "Mô tả bản chất gây mệt mỏi của chuyến đi nên dùng '-ing' là 'exhausting'"),
                    new("{S} felt deeply ___ when the concert was canceled.", "disappointed", "disappointing", "disappoint", "disappoints", "Chỉ cảm giác thất vọng của chủ thể nên dùng '-ed' là 'disappointed'")
                ],
                ContentLevel.B1 =>
                [
                    new("{S} remained ___ by the steady rise in customer ratings.", "encouraged", "encouraging", "encourage", "encourages", "Chỉ trạng thái được khích lệ của chủ thể nên dùng '-ed' là 'encouraged'"),
                    new("{S} described the new onboarding guide as remarkably ___.", "confusing", "confused", "confuse", "confuses", "Mô tả bản chất gây khó hiểu của tài liệu nên dùng '-ing' là 'confusing'"),
                    new("{S} grew ___ after waiting two hours for the courier.", "frustrated", "frustrating", "frustrate", "frustrates", "Diễn tả cảm giác bực bội của chủ thể nên dùng '-ed' là 'frustrated'"),
                    new("{S} shared some genuinely ___ news about the quarterly bonus.", "encouraging", "encouraged", "encourage", "encourages", "Mô tả tính chất đáng khích lệ của tin tức nên dùng '-ing' là 'encouraging'"),
                    new("{S} felt ___ with the accuracy of the final translation.", "satisfied", "satisfying", "satisfy", "satisfies", "Chỉ cảm giác hài lòng của người đánh giá nên dùng '-ed' là 'satisfied'")
                ],
                ContentLevel.B2 =>
                [
                    new("{S} appeared ___ by the sudden volatility in freight rates.", "alarmed", "alarming", "alarm", "alarms", "Chỉ trạng thái lo ngại của chủ thể nên dùng '-ed' là 'alarmed'"),
                    new("{S} delivered a ___ critique of legacy risk models.", "compelling", "compelled", "compel", "compels", "Mô tả tính chất thuyết phục của bài phân tích nên dùng '-ing' là 'compelling'"),
                    new("{S} felt ___ by the sheer volume of compliance filings.", "overwhelmed", "overwhelming", "overwhelm", "overwhelms", "Chỉ trạng thái quá tải của chủ thể nên dùng '-ed' là 'overwhelmed'"),
                    new("{S} flagged an ___ discrepancy in the regional audit.", "alarming", "alarmed", "alarm", "alarms", "Mô tả tính chất đáng báo động của sai lệch nên dùng '-ing' là 'alarming'"),
                    new("{S} was genuinely ___ by the team's rapid recovery.", "impressed", "impressing", "impress", "impresses", "Chỉ cảm xúc ấn tượng của chủ thể nên dùng '-ed' là 'impressed'")
                ],
                ContentLevel.C1 =>
                [
                    new("{S} remained ___ by the tribunal's narrow procedural reasoning.", "perplexed", "perplexing", "perplex", "perplexes", "Chỉ trạng thái bối rối của chủ thể nên dùng '-ed' là 'perplexed'"),
                    new("{S} cited a ___ divergence between headline and core inflation.", "disturbing", "disturbed", "disturb", "disturbs", "Mô tả tính chất đáng lo ngại của sự chênh lệch nên dùng '-ing' là 'disturbing'"),
                    new("{S} seemed ___ by the persistent lack of fiscal transparency.", "exasperated", "exasperating", "exasperate", "exasperates", "Chỉ cảm xúc bức xúc của chủ thể nên dùng '-ed' là 'exasperated'"),
                    new("{S} encountered a ___ set of contradictory archival records.", "perplexing", "perplexed", "perplex", "perplexes", "Mô tả tính chất gây rối trí của bộ hồ sơ nên dùng '-ing' là 'perplexing'"),
                    new("{S} felt ___ after reading the independent peer review.", "reassured", "reassuring", "reassure", "reassures", "Chỉ cảm giác yên tâm của chủ thể nên dùng '-ed' là 'reassured'")
                ],
                ContentLevel.C2 =>
                [
                    new("{S} was deeply ___ by the erosion of multilateral norms.", "disheartened", "disheartening", "dishearten", "disheartens", "Chỉ cảm giác nản lòng của chủ thể nên dùng '-ed' là 'disheartened'"),
                    new("{S} warned of a ___ convergence of debt and demographic pressures.", "daunting", "daunted", "daunt", "daunts", "Mô tả tính chất đáng ngại của thách thức nên dùng '-ing' là 'daunting'"),
                    new("{S} remained ___ despite the unprecedented complexity of the dossier.", "undaunted", "undaunting", "daunt", "daunts", "Chỉ trạng thái không nao núng của chủ thể nên dùng '-ed' là 'undaunted'"),
                    new("{S} found the empirical correlation both subtle and ___.", "illuminating", "illuminated", "illuminate", "illuminates", "Mô tả tính chất soi sáng vấn đề của mối tương quan nên dùng '-ing' là 'illuminating'"),
                    new("{S} looked ___ when the central bank reversed guidance.", "bemused", "bemusing", "bemuse", "bemuses", "Chỉ trạng thái ngạc nhiên bối rối của chủ thể nên dùng '-ed' là 'bemused'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"EDIN-{level}", subjects, items, (subj, item, idx) =>
                new GeneratedSeedDraft(
                    $"EDIN-{level}-{idx:00}",
                    item.Template.Replace("{S}", subj, StringComparison.Ordinal),
                    $"{item.RuleVi.Replace("{S}", subj, StringComparison.Ordinal)}, không nhầm sang '{item.Opposite}'.",
                    item.Correct,
                    [item.Opposite, item.Extra1, item.Extra2]));
        }
    }

    // 23. COMPARATIVE_DOUBLE_MARKING
    private sealed class ComparativeDoubleMarkingRecipe : IPatternRecipe
    {
        public string PatternCode => "COMPARATIVE_DOUBLE_MARKING";

        private sealed record Item(string Template, string Correct, string DoubleWrong, string Wrong2, string Wrong3, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("{S} thinks this blue pen is ___ than the old one.", "better", "more better", "best", "gooder", "'better' đã là dạng so sánh hơn bất quy tắc của 'good', không thêm 'more'"),
                    new("{S} says the new library is ___ than the old room.", "bigger", "more bigger", "biggest", "more big", "Tính từ ngắn 'big' chỉ thêm '-er' thành 'bigger', không ghép 'more bigger'"),
                    new("{S} chose the ___ seat in the small cafe.", "quietest", "most quietest", "more quieter", "quiet", "So sánh nhất của tính từ ngắn là 'quietest', không dùng 'most quietest'"),
                    new("{S} knows that cycling is ___ than walking to school.", "faster", "more faster", "fastest", "more fast", "'faster' đã mang nghĩa so sánh hơn, không thêm 'more'"),
                    new("{S} thinks today's weather is ___ than yesterday's.", "worse", "more worse", "worst", "badder", "'worse' đã là so sánh hơn của 'bad', không dùng 'more worse'")
                ],
                ContentLevel.A2 =>
                [
                    new("{S} found the mountain road ___ than expected.", "narrower", "more narrower", "narrowest", "more narrow", "'narrower' đã là so sánh hơn, không lặp 'more narrower'"),
                    new("{S} picked the ___ suitcase for the weekend flight.", "lightest", "most lightest", "more lighter", "light", "So sánh nhất là 'lightest', không dùng 'most lightest'"),
                    new("{S} noticed the new train is much ___ than the bus.", "cheaper", "more cheaper", "cheapest", "more cheap", "Không ghép 'more' với đuôi '-er' trong 'cheaper'"),
                    new("{S} said this coffee shop is the ___ one on our street.", "busiest", "most busiest", "more busier", "busy", "Tính từ 'busy' chia so sánh nhất là 'busiest', không thêm 'most'"),
                    new("{S} feels ___ today than last Monday.", "healthier", "more healthier", "healthiest", "more healthy", "'healthier' đã là so sánh hơn, không dùng 'more healthier'")
                ],
                ContentLevel.B1 =>
                [
                    new("{S} reported that the updated portal is far ___ than version one.", "simpler", "more simpler", "simplest", "most simplest", "Không dùng trùng 'more' cùng hậu tố '-er'; dạng đúng là 'simpler'"),
                    new("{S} argued that preventive maintenance is ___ than emergency repairs.", "better", "more better", "best", "most best", "'better' là so sánh hơn bất quy tắc, không ghép 'more better'"),
                    new("{S} selected the ___ delivery route among five regional options.", "shortest", "most shortest", "more shorter", "short", "So sánh nhất của tính từ ngắn chỉ dùng '-est' là 'shortest'"),
                    new("{S} observed that summer congestion is ___ than winter traffic.", "heavier", "more heavier", "heaviest", "most heaviest", "Không lặp 'more' trước 'heavier'"),
                    new("{S} confirmed that the revised draft is ___ than the first copy.", "clearer", "more clearer", "clearest", "most clearest", "'clearer' đã mang nghĩa so sánh hơn nên không thêm 'more'")
                ],
                ContentLevel.B2 =>
                [
                    new("{S} demonstrated that automated checks are ___ than manual sampling.", "faster", "more faster", "fastest", "most fastest", "Không kết hợp 'more' với tính từ đuôi '-er'; chọn 'faster'"),
                    new("{S} warned that the liquidity shortfall is ___ than initially projected.", "worse", "more worse", "worst", "most worst", "'worse' đã là dạng so sánh hơn bất quy tắc của 'bad'"),
                    new("{S} identified the ___ vulnerability in the legacy authentication module.", "deepest", "most deepest", "more deeper", "deep", "So sánh nhất là 'deepest', không dùng 'most deepest'"),
                    new("{S} noted that regional compliance rules are ___ than federal baselines.", "stricter", "more stricter", "strictest", "most strictest", "Không lặp 'more' với 'stricter'"),
                    new("{S} concluded that modular architecture offers a ___ outcome than monoliths.", "better", "more better", "best", "most best", "'better' đã là so sánh hơn, không ghép 'more better'")
                ],
                ContentLevel.C1 =>
                [
                    new("{S} contended that the empirical evidence is ___ than earlier reviews suggested.", "stronger", "more stronger", "strongest", "most strongest", "Không ghép 'more' trước tính từ so sánh hơn 'stronger'"),
                    new("{S} highlighted the ___ discrepancy recorded across all twelve cohorts.", "widest", "most widest", "more wider", "wide", "So sánh nhất chuẩn là 'widest', không dùng 'most widest'"),
                    new("{S} argued that sovereign spillovers proved ___ than the baseline model predicted.", "worse", "more worse", "worst", "most worst", "Tránh so sánh kép 'more worse'; đáp án đúng là 'worse'"),
                    new("{S} observed that bilateral treaties are often ___ to amend than multilateral charters.", "easier", "more easier", "easiest", "most easiest", "'easier' đã mang đuôi so sánh hơn, không thêm 'more'"),
                    new("{S} proposed a ___ framework than the antiquated 1998 directive.", "leaner", "more leaner", "leanest", "most leanest", "Không dùng so sánh kép 'more leaner'; chọn 'leaner'")
                ],
                ContentLevel.C2 =>
                [
                    new("{S} maintained that judicial scrutiny must be ___ than executive discretion.", "broader", "more broader", "broadest", "most broadest", "Tránh so sánh kép 'more broader'; dùng 'broader'"),
                    new("{S} pinpointed the ___ flaw in the countercyclical calibration.", "sharpest", "most sharpest", "more sharper", "sharp", "So sánh nhất chuẩn là 'sharpest', không dùng 'most sharpest'"),
                    new("{S} demonstrated that unhedged exposure yields ___ outcomes than indexed debt.", "worse", "more worse", "worst", "most worst", "'worse' là so sánh hơn bất quy tắc, không ghép 'more'"),
                    new("{S} favored a ___ interpretation of the statutory mandate than the majority.", "narrower", "more narrower", "narrowest", "most narrowest", "Không dùng trùng 'more narrower'; đáp án đúng là 'narrower'"),
                    new("{S} judged the revised settlement ___ than prolonged sovereign litigation.", "better", "more better", "best", "most best", "Tránh so sánh kép 'more better'; chọn 'better'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"COMP-{level}", subjects, items, (subj, item, idx) =>
                new GeneratedSeedDraft(
                    $"COMP-{level}-{idx:00}",
                    item.Template.Replace("{S}", subj, StringComparison.Ordinal),
                    $"{item.RuleVi}; vì vậy chọn '{item.Correct}' thay vì '{item.DoubleWrong}'.",
                    item.Correct,
                    [item.DoubleWrong, item.Wrong2, item.Wrong3]));
        }
    }

    // 24. POSSESSIVE_APOSTROPHE_MISSING
    private sealed class PossessiveApostropheRecipe : IPatternRecipe
    {
        public string PatternCode => "POSSESSIVE_APOSTROPHE_MISSING";

        private sealed record Item(string BeforeBlank, string Correct, string AfterBlank, string[] Distractors, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("borrowed", "Minh's", "dictionary for English class.", ["Minhs", "Minh"], "Sở hữu cách của danh từ số ít 'Minh' cần dấu nháy trên và 's' là 'Minh's'"),
                    new("visited the", "teacher's", "office after school.", ["teachers", "teacher"], "Sở hữu cách số ít của 'teacher' là 'teacher's'"),
                    new("fed the cat because", "its", "bowl was completely empty.", ["it's", "its'"], "Tính từ sở hữu của 'it' là 'its' (không có dấu nháy; 'it's' = 'it is')"),
                    new("repaired", "Lan's", "bicycle before the rain.", ["Lans", "Lan"], "Sở hữu cách của tên riêng 'Lan' là 'Lan's'"),
                    new("cleaned the", "children's", "playroom yesterday afternoon.", ["childrens", "childrens'"], "Danh từ số nhiều bất quy tắc 'children' thêm ''s' thành 'children's'")
                ],
                ContentLevel.A2 =>
                [
                    new("checked the", "students'", "notebooks before the final exam.", ["students", "student"], "Danh từ số nhiều tận cùng bằng '-s' ('students') thêm dấu nháy sau 's' thành 'students''"),
                    new("admired the hotel for", "its", "peaceful riverside garden.", ["it's", "its'"], "Tính từ sở hữu không có dấu nháy là 'its'"),
                    new("read", "yesterday's", "newspaper at the coffee shop.", ["yesterdays", "yesterday"], "Sở hữu cách chỉ thời gian dùng 'yesterday's'"),
                    new("found the", "doctor's", "note on the kitchen table.", ["doctors", "doctor"], "Sở hữu cách số ít của 'doctor' là 'doctor's'"),
                    new("joined the", "women's", "volleyball club last month.", ["womens", "womens'"], "Số nhiều bất quy tắc 'women' thêm ''s' thành 'women's'")
                ],
                ContentLevel.B1 =>
                [
                    new("reviewed the", "clients'", "contracts before the quarterly audit.", ["clients", "client", "clients's"], "Danh từ số nhiều 'clients' dùng sở hữu cách với dấu nháy sau '-s' là 'clients''"),
                    new("praised the startup for", "its", "transparent refund policy.", ["it's", "its'", "it"], "Tính từ sở hữu của 'the startup' là 'its', không viết nhầm thành 'it's'"),
                    new("attended", "tomorrow's", "briefing on regional logistics.", ["tomorrows", "tomorrow", "tomorrows'"], "Cụm sở hữu cách chỉ thời gian đúng là 'tomorrow's'"),
                    new("presented the", "director's", "roadmap to every department.", ["directors", "director", "director'"], "Sở hữu cách của danh từ số ít 'director' là 'director's'"),
                    new("took two", "weeks'", "leave after finishing the migration.", ["weeks", "week", "week's"], "Cụm khoảng thời gian số nhiều 'two weeks' dùng sở hữu cách 'weeks''")
                ],
                ContentLevel.B2 =>
                [
                    new("evaluated the", "auditors'", "recommendations during the board call.", ["auditors", "auditor", "auditors's"], "Danh từ số nhiều 'auditors' chia sở hữu cách là 'auditors''"),
                    new("scrutinized the bank's report and", "its", "underlying risk assumptions.", ["it's", "its'", "it"], "Tính từ sở hữu 'its' không dùng dấu nháy trên"),
                    new("cited", "last year's", "benchmark in the executive summary.", ["last years", "last year", "last years'"], "Sở hữu cách số ít của 'last year' là 'last year's'"),
                    new("revised the", "committee's", "charter after the compliance review.", ["committees", "committee", "committees'"], "Danh từ tập hợp số ít 'committee' dùng sở hữu cách 'committee's'"),
                    new("approved a three", "months'", "extension for the pilot factory.", ["months", "month", "month's"], "Khoảng thời gian số nhiều 'three months' dùng 'months''")
                ],
                ContentLevel.C1 =>
                [
                    new("examined the", "regulators'", "joint guidance on algorithmic scoring.", ["regulators", "regulator", "regulators's"], "Danh từ số nhiều 'regulators' chia sở hữu cách là 'regulators''"),
                    new("questioned the treaty and", "its", "ambiguous enforcement mechanism.", ["it's", "its'", "it"], "Tính từ sở hữu tương ứng với 'the treaty' là 'its'"),
                    new("analyzed", "parliament's", "constitutional oversight powers.", ["parliaments", "parliament", "parliaments'"], "Sở hữu cách của danh từ số ít 'parliament' là 'parliament's'"),
                    new("summarized the", "panelists'", "dissenting remarks in the dossier.", ["panelists", "panelist", "panelists's"], "Danh từ số nhiều 'panelists' dùng sở hữu cách 'panelists''"),
                    new("reviewed a", "decade's", "worth of longitudinal climate data.", ["decades", "decade", "decades'"], "Cụm sở hữu cách số ít chuẩn là 'a decade's worth'")
                ],
                ContentLevel.C2 =>
                [
                    new("interrogated the", "jurists'", "divergent readings of the federal clause.", ["jurists", "jurist", "jurists's"], "Danh từ số nhiều 'jurists' dùng sở hữu cách 'jurists''"),
                    new("defended the central bank and", "its", "statutory operational independence.", ["it's", "its'", "it"], "Tính từ sở hữu của danh từ số ít 'the central bank' là 'its'"),
                    new("revisited the", "tribunal's", "seminal ruling on sovereign immunity.", ["tribunals", "tribunal", "tribunals'"], "Sở hữu cách số ít của 'tribunal' là 'tribunal's'"),
                    new("reconciled the", "creditors'", "competing claims during restructuring.", ["creditors", "creditor", "creditors's"], "Danh từ số nhiều 'creditors' chia sở hữu cách là 'creditors''"),
                    new("assessed a", "century's", "accumulation of monetary jurisprudence.", ["centuries", "century", "centuries'"], "Cụm sở hữu cách số ít 'a century's accumulation' dùng ''s'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"POSS-{level}", subjects, items, (subj, item, idx) =>
                new GeneratedSeedDraft(
                    $"POSS-{level}-{idx:00}",
                    $"{subj} {item.BeforeBlank} ___ {item.AfterBlank}",
                    $"{item.RuleVi}; vì vậy đáp án đúng là '{item.Correct}'.",
                    item.Correct,
                    item.Distractors));
        }
    }
}
