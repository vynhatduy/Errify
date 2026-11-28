using Errify.QuestionBank.Domain.Enums;
using Errify.SampleSeedGenerator.Core;
using Errify.SampleSeedGenerator.Lexicon;

namespace Errify.SampleSeedGenerator.Recipes;

public static class SyntaxRecipes
{
    public static IReadOnlyList<IPatternRecipe> All() =>
    [
        new WordOrderAdjectiveNounRecipe(),
        new AuxiliaryMissingRecipe(),
        new ThereIsAreVsHaveRecipe()
    ];

    // 33. WORD_ORDER_ADJECTIVE_NOUN
    private sealed class WordOrderAdjectiveNounRecipe : IPatternRecipe
    {
        public string PatternCode => "WORD_ORDER_ADJECTIVE_NOUN";

        private sealed record Item(string BeforeBlank, string Correct, string AfterBlank, string[] Distractors, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("bought a", "red bicycle", "at the neighborhood shop.", ["bicycle red", "very bicycle red"], "Trong tiếng Anh, tính từ 'red' đứng trước danh từ 'bicycle'"),
                    new("lives in a", "quiet house", "near the primary school.", ["house quiet", "quietly house"], "Tính từ 'quiet' phải đặt trước danh từ 'house'"),
                    new("", "always drinks", "warm milk before bedtime.", ["drinks always", "always drink"], "Trạng từ tần suất 'always' đứng trước động từ thường 'drinks'"),
                    new("wrote a", "short letter", "to an old classmate.", ["letter short", "shortly letter"], "Tính từ 'short' đứng trước danh từ 'letter'"),
                    new("is", "never late", "for the morning class.", ["late never", "never is late"], "Trạng từ tần suất 'never' đứng sau động từ to-be 'is'")
                ],
                ContentLevel.A2 =>
                [
                    new("ordered a", "delicious traditional meal", "at the riverside restaurant.", ["meal traditional delicious", "traditional meal delicious"], "Tính từ ý kiến ('delicious') đứng trước tính từ phân loại ('traditional') và trước danh từ 'meal'"),
                    new("packed a", "light blue jacket", "for the cool evening.", ["jacket light blue", "blue jacket light"], "Cụm tính từ 'light blue' đứng trước danh từ 'jacket'"),
                    new("", "usually takes", "the early bus to downtown.", ["takes usually", "usually take"], "Trạng từ tần suất 'usually' đứng trước động từ thường 'takes'"),
                    new("found an", "interesting local market", "near the train station.", ["market local interesting", "local market interesting"], "Tính từ 'interesting local' đứng trước danh từ 'market'"),
                    new("has", "already finished", "all the weekend homework.", ["finished already", "already finish"], "Trạng từ 'already' đứng giữa trợ động từ 'has' và phân từ 'finished'")
                ],
                ContentLevel.B1 =>
                [
                    new("proposed a", "practical long-term solution", "for warehouse storage.", ["solution practical long-term", "long-term solution practical", "practically long-term solution"], "Cụm tính từ 'practical long-term' đứng trước danh từ 'solution'"),
                    new("", "rarely misses", "a weekly project checkpoint.", ["misses rarely", "rarely miss", "is rarely misses"], "Trạng từ tần suất 'rarely' đứng trước động từ thường 'misses'"),
                    new("designed a", "clean modern dashboard", "for regional managers.", ["dashboard clean modern", "modern dashboard clean", "cleanly modern dashboard"], "Hai tính từ 'clean modern' đứng trước danh từ 'dashboard'"),
                    new("has", "never encountered", "such a polite support agent.", ["encountered never", "never has encountered", "never encounter"], "Trạng từ 'never' đặt giữa trợ động từ 'has' và phân từ 'encountered'"),
                    new("selected an", "experienced senior engineer", "to lead the migration.", ["engineer senior experienced", "senior engineer experienced", "experienced engineer senior"], "Tính từ 'experienced senior' đứng trước danh từ 'engineer'")
                ],
                ContentLevel.B2 =>
                [
                    new("drafted a", "comprehensive fiscal roadmap", "ahead of the summit.", ["roadmap comprehensive fiscal", "fiscal roadmap comprehensive", "comprehensively fiscal roadmap"], "Tính từ 'comprehensive fiscal' đứng trước danh từ 'roadmap'"),
                    new("has", "consistently exceeded", "quarterly quality benchmarks.", ["exceeded consistently", "consistently has exceeded", "consistent exceeded"], "Trạng từ 'consistently' đứng giữa trợ động từ 'has' và phân từ 'exceeded'"),
                    new("commissioned an", "independent external audit", "of regional subsidiaries.", ["audit independent external", "external audit independent", "independently external audit"], "Cụm tính từ 'independent external' đặt trước danh từ 'audit'"),
                    new("seldom", "approves unverified forecasts", "without supporting raw data.", ["unverified forecasts approves", "approves forecasts unverified", "approves seldom unverified forecasts"], "Trật tự chuẩn sau trạng từ 'seldom' là động từ + cụm danh từ 'approves unverified forecasts'"),
                    new("implemented a", "strict internal protocol", "for customer data access.", ["protocol strict internal", "internal protocol strict", "strictly internal protocol"], "Tính từ 'strict internal' đứng trước danh từ 'protocol'")
                ],
                ContentLevel.C1 =>
                [
                    new("authored an", "incisive constitutional critique", "of the emergency bill.", ["critique incisive constitutional", "constitutional critique incisive", "incisively constitutional critique"], "Cụm tính từ 'incisive constitutional' đứng trước danh từ 'critique'"),
                    new("submitted a", "balanced bipartisan amendment", "before the final vote.", ["amendment balanced bipartisan", "bipartisan amendment balanced", "balancedly bipartisan amendment"], "Cụm tính từ 'balanced bipartisan' đứng trước danh từ 'amendment'"),
                    new("has", "repeatedly cautioned", "against unhedged sovereign borrowing.", ["cautioned repeatedly", "repeatedly has cautioned", "repeated cautioned"], "Trạng từ 'repeatedly' đứng giữa 'has' và phân từ 'cautioned'"),
                    new("presented a", "rigorous longitudinal analysis", "of urban emissions.", ["analysis rigorous longitudinal", "longitudinal analysis rigorous", "rigorously longitudinal analysis"], "Cụm tính từ 'rigorous longitudinal' đặt trước danh từ 'analysis'"),
                    new("proposed a", "transparent multilateral mechanism", "for carbon verification.", ["mechanism transparent multilateral", "multilateral mechanism transparent", "transparently multilateral mechanism"], "Tính từ 'transparent multilateral' đứng trước danh từ 'mechanism'")
                ],
                ContentLevel.C2 =>
                [
                    new("delivered a", "parsimonious doctrinal synthesis", "at the Hague symposium.", ["synthesis parsimonious doctrinal", "doctrinal synthesis parsimonious", "parsimoniously doctrinal synthesis"], "Cụm tính từ 'parsimonious doctrinal' đứng trước danh từ 'synthesis'"),
                    new("has", "steadfastly upheld", "statutory central-bank autonomy.", ["upheld steadfastly", "steadfastly has upheld", "steadfast upheld"], "Trạng từ 'steadfastly' đứng giữa 'has' và phân từ 'upheld'"),
                    new("formulated a", "calibrated countercyclical surcharge", "for systemic lenders.", ["surcharge calibrated countercyclical", "countercyclical surcharge calibrated", "calibratedly countercyclical surcharge"], "Cụm tính từ 'calibrated countercyclical' đứng trước danh từ 'surcharge'"),
                    new("documented a", "profound structural asymmetry", "across monetary unions.", ["asymmetry profound structural", "structural asymmetry profound", "profoundly structural asymmetry"], "Tính từ 'profound structural' đặt trước danh từ 'asymmetry'"),
                    new("compiled an", "exhaustive archival compendium", "of bilateral treaties.", ["compendium exhaustive archival", "archival compendium exhaustive", "exhaustively archival compendium"], "Cụm tính từ 'exhaustive archival' đứng trước danh từ 'compendium'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            // For C1 item 2, keep subject-based so all 50 sentences stay unique!
            if (level == ContentLevel.C1)
            {
                items[1] = new("submitted a", "balanced bipartisan amendment", "before the final vote.", ["amendment balanced bipartisan", "bipartisan amendment balanced", "balancedly bipartisan amendment"], "Cụm tính từ 'balanced bipartisan' đứng trước danh từ 'amendment'");
            }

            return RecipeHelpers.CrossProduct($"WORD-{level}", subjects, items, (subj, item, idx) =>
            {
                string sentence = string.IsNullOrEmpty(item.BeforeBlank)
                    ? $"{subj} ___ {item.AfterBlank}"
                    : $"{subj} {item.BeforeBlank} ___ {item.AfterBlank}";
                return new GeneratedSeedDraft(
                    $"WORD-{level}-{idx:00}",
                    sentence,
                    $"{item.RuleVi}; vì vậy đáp án đúng là '{item.Correct}'.",
                    item.Correct,
                    item.Distractors);
            });
        }
    }

    // 34. AUXILIARY_MISSING_IN_QUESTION_OR_NEGATION
    private sealed class AuxiliaryMissingRecipe : IPatternRecipe
    {
        public string PatternCode => "AUXILIARY_MISSING_IN_QUESTION_OR_NEGATION";

        private sealed record Item(string Template, string Correct, string[] Distractors, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("___ {S} like drinking green tea in the morning?", "Does", ["Is", "Do"], "Câu hỏi hiện tại đơn với động từ thường 'like' và chủ ngữ số ít cần trợ động từ 'Does'"),
                    new("{S} ___ go to the night market yesterday.", "did not", ["not", "was not"], "Câu phủ định quá khứ đơn với động từ thường 'go' cần trợ động từ 'did not'"),
                    new("Where ___ {S} live during the school year?", "does", ["is", "do"], "Câu hỏi có từ để hỏi với động từ thường 'live' và chủ ngữ số ít cần 'does'"),
                    new("{S} ___ eat spicy food at lunch.", "does not", ["not", "is not"], "Câu phủ định hiện tại đơn với động từ thường 'eat' cần 'does not'"),
                    new("___ {S} finish the math homework last night?", "Did", ["Was", "Does"], "Câu hỏi quá khứ đơn với động từ thường 'finish' bắt buộc dùng trợ động từ 'Did'")
                ],
                ContentLevel.A2 =>
                [
                    new("What time ___ {S} arrive at the airport yesterday?", "did", ["was", "does"], "Câu hỏi quá khứ đơn với động từ thường 'arrive' cần trợ động từ 'did'"),
                    new("{S} ___ remember the name of that small cafe.", "does not", ["not", "is not"], "Câu phủ định hiện tại đơn với động từ thường 'remember' cần 'does not'"),
                    new("Why ___ {S} choose the train instead of the bus last week?", "did", ["was", "do"], "Câu hỏi quá khứ đơn với động từ thường 'choose' cần 'did'"),
                    new("{S} ___ spend much money during the short trip.", "did not", ["not", "was not"], "Phủ định quá khứ đơn với động từ thường 'spend' dùng 'did not'"),
                    new("How often ___ {S} visit the neighborhood library?", "does", ["is", "do"], "Câu hỏi hiện tại đơn với chủ ngữ số ít và động từ thường 'visit' cần 'does'")
                ],
                ContentLevel.B1 =>
                [
                    new("Why ___ {S} postpone the regional briefing yesterday?", "did", ["was", "does", "has"], "Câu hỏi quá khứ đơn với động từ thường 'postpone' bắt buộc có trợ động từ 'did'"),
                    new("{S} ___ agree with the proposed shipping schedule.", "does not", ["not", "is not", "do not"], "Phủ định hiện tại đơn với chủ ngữ số ít và động từ thường 'agree' dùng 'does not'"),
                    new("When ___ {S} submit the updated invoice last week?", "did", ["was", "does", "had"], "Câu hỏi quá khứ đơn với động từ thường 'submit' cần 'did'"),
                    new("{S} ___ receive the confirmation email before noon yesterday.", "did not", ["not", "was not", "does not"], "Phủ định quá khứ đơn với động từ thường 'receive' cần 'did not'"),
                    new("How ___ {S} measure customer satisfaction each quarter?", "does", ["is", "do", "has"], "Câu hỏi hiện tại đơn với động từ thường 'measure' và chủ ngữ số ít cần 'does'")
                ],
                ContentLevel.B2 =>
                [
                    new("On what grounds ___ {S} reject the vendor's bid last Tuesday?", "did", ["was", "does", "had"], "Câu hỏi quá khứ đơn với động từ thường 'reject' cần trợ động từ 'did'"),
                    new("{S} ___ endorse unverified projections in board memos.", "does not", ["not", "is not", "do not"], "Phủ định hiện tại đơn với chủ ngữ số ít và động từ thường 'endorse' cần 'does not'"),
                    new("How thoroughly ___ {S} audit the regional ledger last quarter?", "did", ["was", "does", "has"], "Câu hỏi quá khứ đơn với động từ thường 'audit' cần trợ động từ 'did'"),
                    new("{S} ___ authorize any overtime payments during the pilot.", "did not", ["not", "was not", "does not"], "Phủ định quá khứ đơn với động từ thường 'authorize' cần 'did not'"),
                    new("Which indicators ___ {S} prioritize when assessing operational risk?", "does", ["is", "do", "has"], "Câu hỏi hiện tại đơn với động từ thường 'prioritize' và chủ ngữ số ít cần 'does'")
                ],
                ContentLevel.C1 =>
                [
                    new("Under what circumstances ___ {S} invoke the safeguard clause?", "does", ["is", "do", "has"], "Câu hỏi hiện tại đơn với động từ thường 'invoke' và chủ ngữ số ít cần 'does'"),
                    new("{S} ___ concur with the majority's fiscal assumptions yesterday.", "did not", ["not", "was not", "does not"], "Phủ định quá khứ đơn với động từ thường 'concur' cần 'did not'"),
                    new("Why ___ {S} abstain from voting on the tariff annex last spring?", "did", ["was", "does", "had"], "Câu hỏi quá khứ đơn với động từ thường 'abstain' cần 'did'"),
                    new("{S} ___ tolerate procedural shortcuts in clinical trials.", "does not", ["not", "is not", "do not"], "Phủ định hiện tại đơn với động từ thường 'tolerate' cần 'does not'"),
                    new("How rigorously ___ {S} verify the archival sources before publication?", "did", ["was", "does", "has"], "Câu hỏi quá khứ đơn với động từ thường 'verify' cần 'did'")
                ],
                ContentLevel.C2 =>
                [
                    new("To what extent ___ {S} attribute the contagion to unhedged leverage?", "does", ["is", "do", "has"], "Câu hỏi hiện tại đơn với động từ thường 'attribute' và chủ ngữ số ít cần 'does'"),
                    new("{S} ___ deviate from established appellate doctrine during the 2022 term.", "did not", ["not", "was not", "does not"], "Phủ định quá khứ đơn với động từ thường 'deviate' cần 'did not'"),
                    new("Why ___ {S} dissent from the tribunal's sovereign immunity ruling?", "did", ["was", "does", "had"], "Câu hỏi quá khứ đơn với động từ thường 'dissent' cần 'did'"),
                    new("{S} ___ rely on procyclical models when setting capital surcharges.", "does not", ["not", "is not", "do not"], "Phủ định hiện tại đơn với động từ thường 'rely' cần 'does not'"),
                    new("How effectively ___ {S} reconcile the conflicting federal statutes last year?", "did", ["was", "does", "has"], "Câu hỏi quá khứ đơn với động từ thường 'reconcile' cần 'did'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"AUXM-{level}", subjects, items, (subj, item, idx) =>
            {
                string subjDisplay = item.Template.StartsWith("{S}", StringComparison.Ordinal)
                    ? subj
                    : (subj.StartsWith("The ", StringComparison.Ordinal) || subj.StartsWith("My ", StringComparison.Ordinal) || subj.StartsWith("Our ", StringComparison.Ordinal) || subj.StartsWith("Her ", StringComparison.Ordinal) || subj.StartsWith("His ", StringComparison.Ordinal)
                        ? RecipeHelpers.LowerFirst(subj)
                        : subj);

                return new GeneratedSeedDraft(
                    $"AUXM-{level}-{idx:00}",
                    item.Template.Replace("{S}", subjDisplay, StringComparison.Ordinal),
                    $"{item.RuleVi}; vì vậy đáp án đúng là '{item.Correct}'.",
                    item.Correct,
                    item.Distractors);
            });
        }
    }

    // 35. THERE_IS_ARE_VS_HAVE_CONFUSION
    private sealed class ThereIsAreVsHaveRecipe : IPatternRecipe
    {
        public string PatternCode => "THERE_IS_ARE_VS_HAVE_CONFUSION";

        private sealed record Item(string Correct, string NounRest, string[] Distractors, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> cities = SharedSubjects.Cities(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("there are", "many small coffee shops along the main street.", ["have", "it has"], "Diễn đạt sự tồn tại với danh từ số nhiều 'many small coffee shops' dùng 'there are', không dùng 'have'"),
                    new("there is", "a quiet public library near the central park.", ["has", "it has"], "Diễn đạt sự tồn tại với danh từ số ít 'a quiet public library' dùng 'there is'"),
                    new("there are", "two clean bus stations downtown.", ["have", "has"], "Với danh từ số nhiều 'two clean bus stations' dùng cấu trúc tồn tại 'there are'"),
                    new("there is", "a lively night market every weekend.", ["has", "have"], "Với danh từ số ít 'a lively night market' dùng 'there is'"),
                    new("there are", "several sunny beaches within twenty minutes.", ["have", "it has"], "Với danh từ số nhiều 'several sunny beaches' dùng 'there are'")
                ],
                ContentLevel.A2 =>
                [
                    new("there is", "a direct express train to the airport every hour.", ["has", "it has"], "Diễn đạt sự tồn tại với danh từ số ít 'a direct express train' dùng 'there is'"),
                    new("there are", "numerous traditional bakeries in the old quarter.", ["have", "has"], "Với danh từ số nhiều 'numerous traditional bakeries' dùng 'there are'"),
                    new("there was", "a sudden heavy rainstorm last night.", ["had", "it had"], "Diễn đạt sự tồn tại trong quá khứ với danh từ số ít dùng 'there was', không dùng 'had'"),
                    new("there were", "over three hundred visitors at the lantern festival.", ["had", "have"], "Sự tồn tại quá khứ với danh từ số nhiều 'over three hundred visitors' dùng 'there were'"),
                    new("there is", "plenty of fresh seafood at the coastal market.", ["has", "have"], "Với danh từ không đếm được 'seafood' dùng 'there is'")
                ],
                ContentLevel.B1 =>
                [
                    new("there has been", "a noticeable increase in bicycle lanes since 2022.", ["has", "it has", "have been"], "Sự tồn tại ở hiện tại hoàn thành với danh từ số ít 'a noticeable increase' dùng 'there has been'"),
                    new("there are", "several co-working hubs catering to remote engineers.", ["have", "has", "it has"], "Diễn đạt sự tồn tại với danh từ số nhiều dùng 'there are', không dịch 'có' thành 'have'"),
                    new("there is", "growing demand for affordable electric scooters.", ["has", "have", "it has"], "Với danh từ không đếm được 'growing demand' dùng 'there is'"),
                    new("there were", "fewer traffic delays after the new bridge opened.", ["had", "have", "was"], "Quá khứ số nhiều ('fewer traffic delays') dùng 'there were'"),
                    new("there will be", "an international design fair next autumn.", ["will have", "has", "have"], "Sự tồn tại ở tương lai dùng 'there will be', không dùng 'will have'")
                ],
                ContentLevel.B2 =>
                [
                    new("there is", "compelling evidence that transit upgrades boost retail sales.", ["has", "have", "it has"], "Với danh từ không đếm được 'compelling evidence' dùng 'there is'"),
                    new("there have been", "repeated calls for stricter urban noise limits.", ["have", "has", "there has been"], "Hiện tại hoàn thành số nhiều ('repeated calls') dùng 'there have been'"),
                    new("there are", "clear regulatory incentives for green building retrofits.", ["have", "has", "it has"], "Danh từ số nhiều 'incentives' dùng cấu trúc tồn tại 'there are'"),
                    new("there was", "minimal disruption during the power-grid upgrade.", ["had", "has", "there were"], "Danh từ không đếm được 'disruption' ở quá khứ dùng 'there was'"),
                    new("there remain", "several unresolved zoning disputes near the port.", ["have", "has", "it has"], "Cấu trúc tồn tại trang trọng số nhiều dùng 'there remain' thay vì 'have'")
                ],
                ContentLevel.C1 =>
                [
                    new("there is", "broad bipartisan consensus on flood-defense investment.", ["has", "have", "it has"], "Với danh từ không đếm được 'consensus' dùng 'there is', không dùng 'has/have'"),
                    new("there have been", "significant breakthroughs in district-heating efficiency.", ["have", "has", "there has been"], "Hiện tại hoàn thành số nhiều ('breakthroughs') dùng 'there have been'"),
                    new("there are", "compelling precedents for municipal green-bond issuance.", ["have", "has", "it has"], "Danh từ số nhiều 'precedents' dùng 'there are'"),
                    new("there exists", "a subtle tension between heritage preservation and density.", ["has", "have", "it has"], "Cấu trúc tồn tại trang trọng số ít dùng 'there exists' thay vì 'has/have'"),
                    new("there were", "sharp disagreements over congestion-pricing zones.", ["had", "have", "there was"], "Quá khứ số nhiều ('disagreements') dùng 'there were'")
                ],
                ContentLevel.C2 =>
                [
                    new("there is", "scant empirical justification for procyclical municipal austerity.", ["has", "have", "it has"], "Với danh từ không đếm được 'justification' dùng 'there is'"),
                    new("there have been", "protracted legal challenges to cross-border data localization.", ["have", "has", "there has been"], "Hiện tại hoàn thành số nhiều ('challenges') dùng 'there have been'"),
                    new("there persists", "a deep-seated skepticism toward opaque algorithmic governance.", ["has", "have", "it has"], "Cấu trúc tồn tại trang trọng số ít dùng 'there persists' thay vì 'has/have'"),
                    new("there are", "striking institutional parallels with nineteenth-century clearinghouses.", ["have", "has", "it has"], "Danh từ số nhiều 'parallels' dùng 'there are'"),
                    new("there appears to be", "growing convergence among regional central banks.", ["has", "have", "it has"], "Cấu trúc tồn tại học thuật số ít dùng 'there appears to be' thay vì 'has/have'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"THRV-{level}", cities, items, (city, item, idx) =>
                new GeneratedSeedDraft(
                    $"THRV-{level}-{idx:00}",
                    $"In {city}, ___ {item.NounRest}",
                    $"{item.RuleVi}; vì vậy đáp án đúng là '{item.Correct}'.",
                    item.Correct,
                    item.Distractors));
        }
    }
}
