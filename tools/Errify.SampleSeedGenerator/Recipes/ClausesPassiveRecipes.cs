using Errify.QuestionBank.Domain.Enums;
using Errify.SampleSeedGenerator.Core;
using Errify.SampleSeedGenerator.Lexicon;

namespace Errify.SampleSeedGenerator.Recipes;

public static class ClausesPassiveRecipes
{
    public static IReadOnlyList<IPatternRecipe> All() =>
    [
        new ConditionalTenseMismatchRecipe(),
        new PassiveMissingBeOrV3Recipe(),
        new PassiveVsActiveVoiceRecipe(),
        new RelativePronounConfusionRecipe(),
        new AlthoughButDoubleConjunctionRecipe()
    ];

    // 28. CONDITIONAL_TENSE_MISMATCH
    private sealed class ConditionalTenseMismatchRecipe : IPatternRecipe
    {
        public string PatternCode => "CONDITIONAL_TENSE_MISMATCH";

        private sealed record Item(string Template, string Correct, string[] Distractors, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("If {S} ___ early, we will catch the morning train.", "arrives", ["will arrive", "arrived"], "Câu điều kiện loại 1 dùng thì hiện tại đơn trong mệnh đề 'if', không dùng 'will'"),
                    new("If it rains tonight, {S} ___ at home and read.", "will stay", ["stays", "stayed"], "Mệnh đề chính câu điều kiện loại 1 dùng 'will + V nguyên mẫu' là 'will stay'"),
                    new("If {S} ___ harder, the next quiz will be much easier.", "studies", ["will study", "studied"], "Trong mệnh đề 'if' loại 1 chỉ dùng hiện tại đơn 'studies', không đặt 'will'"),
                    new("If the shop is open, {S} ___ fresh bread for dinner.", "will buy", ["bought", "buying"], "Mệnh đề chính của câu điều kiện loại 1 dùng 'will buy'"),
                    new("If {S} ___ the bus, there will be another one in ten minutes.", "misses", ["will miss", "missed"], "Mệnh đề 'if' loại 1 dùng hiện tại đơn 'misses'")
                ],
                ContentLevel.A2 =>
                [
                    new("If {S} ___ more free time, a weekend trip to Da Lat would be lovely.", "had", ["would have", "has"], "Câu điều kiện loại 2 dùng quá khứ đơn trong mệnh đề 'if' ('had'), không dùng 'would'"),
                    new("If the weather improved, {S} ___ cycling along the river.", "would go", ["will go", "goes"], "Mệnh đề chính câu điều kiện loại 2 dùng 'would + V nguyên mẫu' là 'would go'"),
                    new("If {S} ___ the early flight, we will meet at noon.", "books", ["will book", "would book"], "Câu điều kiện loại 1 dùng hiện tại đơn 'books' trong mệnh đề 'if'"),
                    new("If I were {S}, I ___ that helpful offer right away.", "would accept", ["will accept", "accepted"], "Câu điều kiện loại 2 dùng 'would accept' ở mệnh đề chính"),
                    new("If {S} ___ closer to the office, commuting would take ten minutes.", "lived", ["would live", "will live"], "Mệnh đề 'if' loại 2 dùng quá khứ đơn 'lived'")
                ],
                ContentLevel.B1 =>
                [
                    new("If {S} ___ the updated invoice today, accounting will process it tomorrow.", "submits", ["will submit", "would submit", "submitted"], "Câu điều kiện loại 1 dùng hiện tại đơn 'submits' trong mệnh đề 'if'"),
                    new("If the budget were larger, {S} ___ two more junior engineers.", "would hire", ["will hire", "hired", "hires"], "Câu điều kiện loại 2 (mệnh đề if dùng 'were') phối hợp với 'would hire' ở mệnh đề chính"),
                    new("If {S} ___ the backup earlier, the team would not have lost the file.", "had saved", ["would have saved", "saved", "saves"], "Câu điều kiện loại 3 dùng quá khứ hoàn thành 'had saved' trong mệnh đề 'if'"),
                    new("If the shipment arrives on time, {S} ___ every regional branch.", "will notify", ["would notify", "notified", "notifies"], "Câu điều kiện loại 1 phối hợp với 'will notify' ở mệnh đề chính"),
                    new("If {S} ___ about the schedule change, the meeting would have started earlier.", "had known", ["knew", "would know", "knows"], "Câu điều kiện loại 3 cần 'had known' trong mệnh đề 'if'")
                ],
                ContentLevel.B2 =>
                [
                    new("If {S} ___ the anomaly last month, the recall would have been avoided.", "had detected", ["detected", "would have detected", "detects"], "Câu điều kiện loại 3 dùng 'had + V3' ('had detected') trong mệnh đề 'if'"),
                    new("If regional tariffs rose sharply, {S} ___ supplier contracts across ASEAN.", "would renegotiate", ["will renegotiate", "renegotiated", "renegotiates"], "Câu điều kiện loại 2 cần 'would renegotiate' ở mệnh đề chính"),
                    new("If the pilot succeeds, {S} ___ the automation rollout nationwide.", "will authorize", ["would authorize", "authorized", "authorizes"], "Câu điều kiện loại 1 dùng 'will authorize' ở mệnh đề chính"),
                    new("If {S} ___ the compliance memo earlier, the audit would have passed smoothly.", "had reviewed", ["would review", "reviewed", "reviews"], "Mệnh đề 'if' loại 3 bắt buộc dùng quá khứ hoàn thành 'had reviewed'"),
                    new("If borrowing costs fell next year, {S} ___ refinancing the warehouse.", "would consider", ["will consider", "considered", "considers"], "Mệnh đề chính câu điều kiện loại 2 dùng 'would consider'")
                ],
                ContentLevel.C1 =>
                [
                    new("Had {S} ___ the warning signs in 2021, the shortfall would have been contained.", "heeded", ["would heed", "heeds", "heeding"], "Đảo ngữ câu điều kiện loại 3 ('Had + S + V3') cần phân từ hai 'heeded'"),
                    new("Should volatility intensify, {S} ___ an emergency liquidity briefing.", "will convene", ["would have convened", "convened", "convening"], "Đảo ngữ điều kiện loại 1 ('Should + S + V') phối hợp với 'will convene' ở mệnh đề chính"),
                    new("Were {S} to resign unexpectedly, the council ___ a lengthy transition.", "would face", ["will face", "faced", "faces"], "Đảo ngữ điều kiện loại 2 ('Were + S + to-V') phối hợp với 'would face'"),
                    new("If {S} ___ the dissenting brief last spring, the panel would have revised its ruling.", "had endorsed", ["endorsed", "would have endorsed", "endorses"], "Câu điều kiện loại 3 dùng quá khứ hoàn thành 'had endorsed' trong mệnh đề 'if'"),
                    new("If the treaty had included binding penalties, {S} ___ it without hesitation.", "would have ratified", ["will ratify", "ratified", "would ratify"], "Mệnh đề chính câu điều kiện loại 3 dùng 'would have + V3' là 'would have ratified'")
                ],
                ContentLevel.C2 =>
                [
                    new("Had {S} ___ countercyclical buffers earlier, the credit crunch would have been milder.", "enacted", ["would enact", "enacts", "enacting"], "Đảo ngữ điều kiện loại 3 ('Had + S + V3') cần phân từ hai 'enacted'"),
                    new("Were {S} to overturn the precedent, lower courts ___ immediate uncertainty.", "would confront", ["will confront", "confronted", "confronts"], "Đảo ngữ điều kiện loại 2 ('Were + S + to-V') đi với 'would confront'"),
                    new("If the sovereign accord had collapsed, {S} ___ emergency swap lines.", "would have activated", ["will activate", "activated", "would activate"], "Mệnh đề chính điều kiện loại 3 dùng 'would have activated'"),
                    new("Should the statute prove ambiguous, {S} ___ clarifying guidance promptly.", "will issue", ["would have issued", "issued", "issuing"], "Đảo ngữ điều kiện loại 1 ('Should + S + V') đi với 'will issue'"),
                    new("If {S} ___ the archival correspondence sooner, the monograph would have taken a different turn.", "had uncovered", ["uncovered", "would have uncovered", "uncovers"], "Mệnh đề 'if' điều kiện loại 3 bắt buộc dùng 'had uncovered'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"COND-{level}", subjects, items, (subj, item, idx) =>
                new GeneratedSeedDraft(
                    $"COND-{level}-{idx:00}",
                    item.Template.Replace("{S}", subj, StringComparison.Ordinal),
                    $"{item.RuleVi}; vì vậy đáp án đúng là '{item.Correct}'.",
                    item.Correct,
                    item.Distractors));
        }
    }

    // 29. PASSIVE_MISSING_BE_OR_V3
    private sealed class PassiveMissingBeOrV3Recipe : IPatternRecipe
    {
        public string PatternCode => "PASSIVE_MISSING_BE_OR_V3";

        private sealed record Item(string Rest, string Correct, string[] Distractors, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            // Passive subjects: 10 singular nouns/items per level
            string[] subjects = level switch
            {
                ContentLevel.A1 => ["The classroom", "This notebook", "The morning meal", "The blue bicycle", "The front door", "The small garden", "The library desk", "The school bag", "The kitchen floor", "The water bottle"],
                ContentLevel.A2 => ["The train ticket", "The museum brochure", "The hotel room", "The winter jacket", "The wooden bridge", "The parcel box", "The bus schedule", "The local bakery", "The concert hall", "The travel map"],
                ContentLevel.B1 => ["The quarterly report", "The backup server", "The client contract", "The safety manual", "The regional warehouse", "The training video", "The mobile update", "The invoice ledger", "The delivery route", "The survey summary"],
                ContentLevel.B2 => ["The compliance audit", "The logistics platform", "The merger blueprint", "The vendor agreement", "The risk framework", "The cloud cluster", "The budget forecast", "The security patch", "The patent filing", "The procurement policy"],
                ContentLevel.C1 => ["The draft directive", "The clinical dataset", "The bilateral charter", "The appellate opinion", "The tariff schedule", "The archival dossier", "The carbon registry", "The oversight protocol", "The econometric model", "The parliamentary brief"],
                ContentLevel.C2 => ["The statutory decree", "The sovereign prospectus", "The prudential mandate", "The arbitration award", "The monetary framework", "The constitutional treatise", "The liquidity facility", "The empirical monograph", "The fiscal covenant", "The doctrinal commentary"],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("every afternoon before five o'clock.", "is cleaned", ["cleaned", "is clean"], "Câu bị động hiện tại đơn cần đủ 'is + V3/ed' là 'is cleaned'"),
                    new("by our teacher yesterday morning.", "was checked", ["checked", "was check"], "Câu bị động quá khứ đơn cần 'was + V3/ed' là 'was checked'"),
                    new("before the guests arrive tonight.", "will be prepared", ["will prepare", "will be prepare"], "Câu bị động tương lai đơn cần 'will be + V3/ed' là 'will be prepared'"),
                    new("with great care every week.", "is washed", ["washed", "is washing"], "Câu bị động hiện tại đơn dùng 'is washed'"),
                    new("by the staff last Monday.", "was repaired", ["repaired", "was repair"], "Câu bị động quá khứ đơn dùng 'was repaired'")
                ],
                ContentLevel.A2 =>
                [
                    new("at the central station yesterday evening.", "was delivered", ["delivered", "was deliver"], "Câu bị động quá khứ đơn cần đủ 'was + V3/ed' là 'was delivered'"),
                    new("for visitors every Saturday morning.", "is opened", ["opened", "is openning"], "Câu bị động hiện tại đơn dùng 'is opened'"),
                    new("by a skilled local carpenter last year.", "was built", ["built", "was build"], "Câu bị động quá khứ đơn với bất quy tắc 'build' là 'was built'"),
                    new("before the holiday season begins.", "will be painted", ["will painted", "will be paint"], "Câu bị động tương lai đơn cần 'will be painted'"),
                    new("in three different languages today.", "is printed", ["printed", "is print"], "Câu bị động hiện tại đơn dùng 'is printed'")
                ],
                ContentLevel.B1 =>
                [
                    new("by the operations team before yesterday's deadline.", "was finalized", ["finalized", "was finalize", "was finalizing"], "Câu bị động quá khứ đơn cần đủ 'was + V3/ed' là 'was finalized'"),
                    new("automatically at midnight every Sunday.", "is backed up", ["backed up", "is back up", "backing up"], "Câu bị động hiện tại đơn cần 'is + V3' là 'is backed up'"),
                    new("by senior management since last quarter.", "has been approved", ["has approved", "has been approve", "been approved"], "Câu bị động hiện tại hoàn thành cần đủ 'has been + V3' là 'has been approved'"),
                    new("before the external audit starts next week.", "must be verified", ["must verified", "must be verify", "must verifying"], "Bị động với động từ khuyết thiếu cần 'must be + V3' là 'must be verified'"),
                    new("to all regional offices yesterday afternoon.", "was distributed", ["distributed", "was distribute", "was distributing"], "Câu bị động quá khứ đơn dùng 'was distributed'")
                ],
                ContentLevel.B2 =>
                [
                    new("by two independent firms last quarter.", "was audited", ["audited", "was audit", "was auditing"], "Câu bị động quá khứ đơn cần đủ 'was + V3/ed' là 'was audited'"),
                    new("to meet stricter privacy standards since 2023.", "has been redesigned", ["has redesigned", "has been redesign", "been redesigned"], "Bị động hiện tại hoàn thành bắt buộc có 'has been + V3' là 'has been redesigned'"),
                    new("without written board authorization.", "cannot be altered", ["cannot altered", "cannot be alter", "cannot altering"], "Bị động sau modal cần 'cannot be + V3' là 'cannot be altered'"),
                    new("during last Tuesday's steering meeting.", "was endorsed", ["endorsed", "was endorse", "was endorsing"], "Câu bị động quá khứ đơn cần 'was endorsed'"),
                    new("across all European subsidiaries next month.", "will be deployed", ["will deployed", "will be deploy", "will deploying"], "Bị động tương lai đơn cần đủ 'will be + V3' là 'will be deployed'")
                ],
                ContentLevel.C1 =>
                [
                    new("by parliamentary counsel before the final reading.", "was amended", ["amended", "was amend", "was amending"], "Câu bị động quá khứ đơn cần 'was + V3/ed' là 'was amended'"),
                    new("under rigorous peer scrutiny for over a year.", "has been scrutinized", ["has scrutinized", "has been scrutinize", "been scrutinized"], "Bị động hiện tại hoàn thành cần 'has been scrutinized'"),
                    new("prior to formal treaty ratification.", "must be corroborated", ["must corroborated", "must be corroborate", "must corroborating"], "Bị động với modal cần 'must be + V3' là 'must be corroborated'"),
                    new("in the official gazette last November.", "was promulgated", ["promulgated", "was promulgate", "was promulgating"], "Câu bị động quá khứ đơn cần 'was promulgated'"),
                    new("by an independent tribunal next spring.", "will be adjudicated", ["will adjudicated", "will be adjudicate", "will adjudicating"], "Bị động tương lai đơn cần 'will be adjudicated'")
                ],
                ContentLevel.C2 =>
                [
                    new("by the appellate bench in a unanimous opinion.", "was upheld", ["upheld", "was uphold", "was upholding"], "Bị động quá khứ đơn với động từ bất quy tắc 'uphold' là 'was upheld'"),
                    new("repeatedly in comparative legal scholarship since 2018.", "has been cited", ["has cited", "has been cite", "been cited"], "Bị động hiện tại hoàn thành cần 'has been cited'"),
                    new("only through a two-thirds legislative supermajority.", "can be repealed", ["can repealed", "can be repeal", "can repealing"], "Bị động sau modal cần 'can be + V3' là 'can be repealed'"),
                    new("after exhaustive econometric stress testing last winter.", "was recalibrated", ["recalibrated", "was recalibrate", "was recalibrating"], "Bị động quá khứ đơn cần 'was recalibrated'"),
                    new("into domestic banking law before year-end.", "will be transposed", ["will transposed", "will be transpose", "will transposing"], "Bị động tương lai đơn cần 'will be transposed'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"PASM-{level}", subjects, items, (subj, item, idx) =>
                new GeneratedSeedDraft(
                    $"PASM-{level}-{idx:00}",
                    $"{subj} ___ {item.Rest}",
                    $"Chủ ngữ '{subj}' chịu tác động nên phải chia thể bị động: {item.RuleVi}.",
                    item.Correct,
                    item.Distractors));
        }
    }

    // 30. PASSIVE_VS_ACTIVE_VOICE_ERROR
    private sealed class PassiveVsActiveVoiceRecipe : IPatternRecipe
    {
        public string PatternCode => "PASSIVE_VS_ACTIVE_VOICE_ERROR";

        private sealed record Item(string Subject, string Correct, string Rest, string[] Distractors, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            string[] timeContexts = level switch
            {
                ContentLevel.A1 => ["Yesterday morning,", "Last Sunday,", "Two days ago,", "Last Friday,", "Yesterday evening,", "Last Monday,", "On Tuesday,", "Last weekend,", "Three days ago,", "On Saturday,"],
                ContentLevel.A2 => ["During the holiday,", "In the morning,", "After the storm,", "Before noon,", "At the station,", "In downtown Hue,", "Near the bridge,", "On the highway,", "Last November,", "At the airport,"],
                ContentLevel.B1 => ["During the quarterly review,", "Following the update,", "Across the northern branch,", "Before the launch,", "In the third quarter,", "At the annual summit,", "Throughout the pilot,", "After the inspection,", "During peak traffic,", "In the warehouse,"],
                ContentLevel.B2 => ["Following the merger,", "Across all regional hubs,", "During the stress test,", "In the fiscal report,", "Before the board vote,", "After the policy shift,", "Throughout the transition,", "At the Zurich forum,", "During the audit cycle,", "In the final quarter,"],
                ContentLevel.C1 => ["During the parliamentary inquiry,", "Following the liquidity shock,", "In the appellate dossier,", "Across member jurisdictions,", "Prior to treaty ratification,", "Throughout the fiscal year,", "At the Geneva plenary,", "After the regulatory overhaul,", "During the 2023 hearings,", "In the empirical review,"],
                ContentLevel.C2 => ["Following the sovereign restructuring,", "During the interwar recession,", "Across euro-area bond markets,", "In the landmark ruling,", "Throughout the tightening cycle,", "Prior to the bilateral accord,", "At the Hague tribunal,", "After the prudential reform,", "During the stress episode,", "In the longitudinal study,"],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("a sudden accident", "happened", "outside the school gate.", ["was happened", "is happened"], "'happen' là nội động từ nên không chia thể bị động ('was happened' sai)"),
                    new("the old wooden bridge", "was painted", "by local workers.", ["painted", "paints"], "Chủ ngữ 'the old wooden bridge' chịu tác động nên dùng bị động 'was painted'"),
                    new("a bright rainbow", "appeared", "in the eastern sky.", ["was appeared", "is appeared"], "'appear' là nội động từ, không chia bị động"),
                    new("all the classroom windows", "were cleaned", "before the guests came.", ["cleaned", "clean"], "Chủ ngữ 'windows' chịu tác động nên dùng bị động 'were cleaned'"),
                    new("the morning express train", "arrived", "exactly on schedule.", ["was arrived", "is arrived"], "'arrive' là nội động từ, không dùng thể bị động")
                ],
                ContentLevel.A2 =>
                [
                    new("a power outage", "occurred", "across three quiet streets.", ["was occurred", "is occurred"], "'occur' là nội động từ nên luôn dùng chủ động 'occurred'"),
                    new("the lost suitcase", "was returned", "to the owner safely.", ["returned", "returns"], "Chủ ngữ 'the lost suitcase' chịu tác động nên dùng bị động 'was returned'"),
                    new("the heavy fog", "disappeared", "shortly after sunrise.", ["was disappeared", "is disappeared"], "'disappear' là nội động từ, không chia bị động"),
                    new("fifty fresh loaves", "were baked", "by the neighborhood bakery.", ["baked", "bake"], "Chủ ngữ 'loaves' chịu tác động nên dùng bị động 'were baked'"),
                    new("the ticket price", "rose", "by ten percent.", ["was risen", "is risen"], "'rise' là nội động từ, không chia bị động")
                ],
                ContentLevel.B1 =>
                [
                    new("an unexpected server glitch", "occurred", "during peak checkout hours.", ["was occurred", "had been occurred", "is occurred"], "'occur' là nội động từ nên không bao giờ chia thể bị động"),
                    new("the revised safety policy", "was approved", "by the steering committee.", ["approved", "approves", "has approved"], "'the revised safety policy' là đối tượng được duyệt nên dùng bị động 'was approved'"),
                    new("several new challenges", "arose", "during the software migration.", ["were arisen", "was arisen", "are arisen"], "'arise' là nội động từ, không dùng thể bị động"),
                    new("over two hundred parcels", "were inspected", "by customs officers.", ["inspected", "inspect", "have inspected"], "'parcels' chịu tác động kiểm tra nên dùng bị động 'were inspected'"),
                    new("the seasonal demand", "remained", "remarkably steady.", ["was remained", "is remained", "has been remained"], "'remain' là nội động từ, không chia bị động")
                ],
                ContentLevel.B2 =>
                [
                    new("a sharp drop in freight volume", "happened", "without prior warning.", ["was happened", "had been happened", "is happened"], "'happen' là nội động từ nên không chia thể bị động"),
                    new("the confidential ledger", "was encrypted", "by the security team.", ["encrypted", "encrypts", "has encrypted"], "Chủ ngữ 'the confidential ledger' chịu tác động nên dùng bị động 'was encrypted'"),
                    new("serious compliance gaps", "emerged", "during the second review.", ["were emerged", "was emerged", "are emerged"], "'emerge' là nội động từ, không dùng thể bị động"),
                    new("three legacy warehouses", "were consolidated", "into a single hub.", ["consolidated", "consolidate", "have consolidated"], "'warehouses' chịu tác động gộp lại nên dùng bị động 'were consolidated'"),
                    new("operating margins", "declined", "despite record sales.", ["were declined", "was declined", "are declined"], "'decline' (giảm sút) là nội động từ, không chia bị động")
                ],
                ContentLevel.C1 =>
                [
                    new("unforeseen diplomatic friction", "arose", "over the enforcement annex.", ["was arisen", "had been arisen", "is arisen"], "'arise' là nội động từ nên không chia bị động"),
                    new("the disputed statute", "was scrutinized", "by constitutional scholars.", ["scrutinized", "scrutinizes", "has scrutinized"], "'the disputed statute' chịu tác động rà soát nên dùng bị động 'was scrutinized'"),
                    new("structural disparities", "persisted", "despite targeted subsidies.", ["were persisted", "was persisted", "are persisted"], "'persist' là nội động từ, không chia thể bị động"),
                    new("the clinical samples", "were anonymized", "before external distribution.", ["anonymized", "anonymize", "have anonymized"], "'samples' chịu tác động ẩn danh hóa nên dùng bị động 'were anonymized'"),
                    new("an unprecedented consensus", "emerged", "among the twelve delegates.", ["was emerged", "is emerged", "had been emerged"], "'emerge' là nội động từ, không dùng bị động")
                ],
                ContentLevel.C2 =>
                [
                    new("systemic liquidity stress", "ensued", "almost immediately after the default.", ["was ensued", "is ensued", "had been ensued"], "'ensue' là nội động từ nên không bao giờ chia thể bị động"),
                    new("the bilateral covenant", "was ratified", "by all signatory legislatures.", ["ratified", "ratifies", "has ratified"], "'the bilateral covenant' chịu tác động phê chuẩn nên dùng bị động 'was ratified'"),
                    new("procyclical capital flows", "subsided", "once benchmark rates stabilized.", ["were subsided", "was subsided", "are subsided"], "'subside' là nội động từ, không chia bị động"),
                    new("legacy valuation models", "were superseded", "by stochastic stress tests.", ["superseded", "supersede", "have superseded"], "'legacy valuation models' chịu tác động thay thế nên dùng bị động 'were superseded'"),
                    new("doctrinal inconsistencies", "abounded", "across appellate circuits.", ["were abounded", "was abounded", "are abounded"], "'abound' là nội động từ thuần túy, không bao giờ chia thể bị động")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"PVAC-{level}", timeContexts, items, (ctx, item, idx) =>
                new GeneratedSeedDraft(
                    $"PVAC-{level}-{idx:00}",
                    $"{ctx} {item.Subject} ___ {item.Rest}",
                    $"{item.RuleVi}; vì vậy đáp án đúng là '{item.Correct}'.",
                    item.Correct,
                    item.Distractors));
        }
    }

    // 31. RELATIVE_PRONOUN_CONFUSION
    private sealed class RelativePronounConfusionRecipe : IPatternRecipe
    {
        public string PatternCode => "RELATIVE_PRONOUN_CONFUSION";

        private sealed record Item(string BeforeBlank, string Correct, string AfterBlank, string[] Distractors, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("met the teacher", "who", "teaches English in room five.", ["which", "where"], "Thay thế cho danh từ chỉ người 'the teacher' làm chủ ngữ nên dùng 'who'"),
                    new("bought a blue bike", "which", "has a bright front basket.", ["who", "where"], "Thay thế cho vật 'a blue bike' làm chủ ngữ nên dùng 'which'"),
                    new("visited the quiet town", "where", "our grandparents were born.", ["which", "who"], "Chỉ nơi chốn (tương đương 'in which') cho 'the quiet town' dùng trạng từ quan hệ 'where'"),
                    new("helped the neighbor", "whose", "garden was flooded last night.", ["who", "which"], "Chỉ quan hệ sở hữu ('của người hàng xóm') dùng đại từ quan hệ 'whose'"),
                    new("remembers the sunny day", "when", "we first met at school.", ["where", "which"], "Chỉ thời gian ('the sunny day') dùng trạng từ quan hệ 'when'")
                ],
                ContentLevel.A2 =>
                [
                    new("thanked the doctor", "who", "explained the medicine clearly.", ["which", "whose"], "Đại từ quan hệ chỉ người làm chủ ngữ là 'who'"),
                    new("found the library book", "which", "had been missing for two weeks.", ["who", "where"], "Đại từ quan hệ chỉ vật làm chủ ngữ là 'which'"),
                    new("booked a small hotel", "where", "guests can borrow free bicycles.", ["which", "whose"], "Chỉ địa điểm xảy ra hành động dùng 'where'"),
                    new("spoke with a student", "whose", "essay won the regional prize.", ["who", "which"], "Trước danh từ 'essay' để chỉ sở hữu dùng 'whose'"),
                    new("chose a weekend", "when", "the mountain trails are dry.", ["where", "who"], "Chỉ mốc thời gian dùng trạng từ quan hệ 'when'")
                ],
                ContentLevel.B1 =>
                [
                    new("interviewed an engineer", "whose", "prototype reduced power use by thirty percent.", ["who", "which", "whom"], "Chỉ quan hệ sở hữu trước danh từ 'prototype' phải dùng 'whose'"),
                    new("visited the logistics hub", "where", "all regional parcels are sorted.", ["which", "who", "whose"], "Mệnh đề sau đủ chủ-vị chỉ nơi chốn nên dùng 'where'"),
                    new("reviewed the contract,", "which", "included a clear warranty clause.", ["that", "who", "where"], "Mệnh đề quan hệ không xác định (sau dấu phẩy) chỉ vật bắt buộc dùng 'which', không dùng 'that'"),
                    new("praised the coordinator", "who", "resolved the scheduling conflict promptly.", ["which", "where", "whose"], "Chỉ người làm chủ ngữ cho 'resolved' dùng 'who'"),
                    new("explained the reason", "why", "the product launch moved to October.", ["which", "where", "who"], "Sau danh từ 'the reason' dùng trạng từ quan hệ 'why'")
                ],
                ContentLevel.B2 =>
                [
                    new("consulted the legal advisor,", "who", "specializes in cross-border licensing.", ["that", "which", "whose"], "Mệnh đề quan hệ không xác định (sau dấu phẩy) chỉ người dùng 'who', không dùng 'that'"),
                    new("examined the mechanism", "by which", "automated bids are prioritized.", ["by that", "by who", "where"], "Sau giới từ 'by' chỉ vật bắt buộc dùng 'by which', không dùng 'by that'"),
                    new("met the founder", "whose", "strategy transformed regional e-commerce.", ["who", "whom", "which"], "Chỉ sở hữu trước danh từ 'strategy' dùng 'whose'"),
                    new("audited the facility", "where", "high-precision sensors are calibrated.", ["which", "whose", "who"], "Chỉ nơi chốn với mệnh đề đầy đủ phía sau dùng 'where'"),
                    new("cited a 2022 study,", "which", "contradicted earlier market forecasts.", ["that", "who", "where"], "Mệnh đề quan hệ không xác định chỉ vật sau dấu phẩy phải dùng 'which'")
                ],
                ContentLevel.C1 =>
                [
                    new("corresponded with the diplomat with", "whom", "the trade annex was negotiated.", ["who", "that", "which"], "Ngay sau giới từ 'with' chỉ người, tiếng Anh trang trọng bắt buộc dùng 'whom' thay vì 'who'"),
                    new("highlighted the framework", "in which", "municipal bonds are regulated.", ["in that", "in who", "where"], "Cấu trúc 'giới từ + which' chỉ phạm vi quy định dùng 'in which', không dùng 'in that'"),
                    new("cited an economist", "whose", "monograph reshaped central-bank thinking.", ["who", "whom", "which"], "Chỉ sở hữu trước 'monograph' dùng đại từ quan hệ 'whose'"),
                    new("addressed the summit,", "which", "convened delegates from forty states.", ["that", "who", "where"], "Mệnh đề quan hệ không xác định sau dấu phẩy chỉ sự kiện dùng 'which'"),
                    new("visited the archive", "where", "nineteenth-century treaties are preserved.", ["which", "who", "whose"], "Chỉ nơi lưu giữ với mệnh đề đủ thành phần dùng 'where'")
                ],
                ContentLevel.C2 =>
                [
                    new("referenced the precedent", "on which", "the appellate majority relied.", ["on that", "on who", "where"], "Sau giới từ 'on' chỉ vật bắt buộc dùng 'on which', không dùng 'on that'"),
                    new("debated the jurist", "whose", "concurring opinion narrowed executive scope.", ["who", "whom", "which"], "Chỉ quan hệ sở hữu trước 'concurring opinion' dùng 'whose'"),
                    new("scrutinized the clause,", "which", "had lain dormant for half a century.", ["that", "who", "where"], "Mệnh đề quan hệ không xác định sau dấu phẩy chỉ vật dùng 'which'"),
                    new("identified the juncture", "at which", "fiscal stimulus turns procyclical.", ["at that", "at who", "which"], "Cụm 'the juncture at which' cần 'at which' (không dùng 'at that')"),
                    new("testified before the tribunal", "to which", "sovereign disputes are referred.", ["to that", "to who", "where"], "Sau giới từ 'to' chỉ cơ quan/vật dùng 'to which', không dùng 'to that'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            if (level == ContentLevel.C1)
            {
                items[0] = new("corresponded with the diplomat with", "whom", "the trade annex was negotiated.", ["who", "that", "which"], "Ngay sau giới từ 'with' chỉ người, tiếng Anh trang trọng bắt buộc dùng 'whom' thay vì 'who'");
                items[1] = new("highlighted the framework", "in which", "municipal bonds are regulated.", ["in that", "in who", "where"], "Cấu trúc 'giới từ + which' chỉ phạm vi quy định dùng 'in which', không dùng 'in that'");
            }

            return RecipeHelpers.CrossProduct($"RELP-{level}", subjects, items, (subj, item, idx) =>
                new GeneratedSeedDraft(
                    $"RELP-{level}-{idx:00}",
                    $"{subj} {item.BeforeBlank} ___ {item.AfterBlank}",
                    $"{item.RuleVi}; vì vậy đáp án đúng là '{item.Correct}'.",
                    item.Correct,
                    item.Distractors));
        }
    }

    // 32. ALTHOUGH_BUT_DOUBLE_CONJUNCTION
    private sealed class AlthoughButDoubleConjunctionRecipe : IPatternRecipe
    {
        public string PatternCode => "ALTHOUGH_BUT_DOUBLE_CONJUNCTION";

        private sealed record Item(string Template, string Correct, string[] Distractors, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            IReadOnlyList<string> cities = SharedSubjects.Cities(level);
            (string Subject, string City)[] contexts = subjects.Zip(cities, static (s, c) => (s, c)).ToArray();
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("Although it rained heavily in {C}, ___ walked to school on time.", "{S}", ["but {S}", "however {S}"], "Đã có liên từ 'Although' ở đầu câu thì không thêm 'but' ở mệnh đề chính"),
                    new("Because the bus in {C} was late, ___ took a taxi to work.", "{S}", ["so {S}", "therefore {S}"], "Đã có 'Because' ở mệnh đề nguyên nhân thì không thêm 'so' ở mệnh đề kết quả"),
                    new("Although the entrance quiz in {C} was hard, ___ got a very good score.", "{S}", ["but {S}", "however {S}"], "Không dùng cặp 'Although ... but' trong cùng một câu tiếng Anh"),
                    new("Because the travel bag in {C} was heavy, ___ asked a friend for help.", "{S}", ["so {S}", "and so {S}"], "Không dùng đồng thời 'Because ... so' trong cùng một câu"),
                    new("Though the cafe in {C} was crowded, ___ found a quiet corner seat.", "{S}", ["but {S}", "however {S}"], "Đã có 'Though' thì mệnh đề sau bắt đầu trực tiếp bằng chủ ngữ, không thêm 'but'")
                ],
                ContentLevel.A2 =>
                [
                    new("Although the flight to {C} was delayed, ___ stayed calm at the gate.", "{S}", ["but {S}", "however {S}"], "Không lặp 'but' sau mệnh đề mở đầu bằng 'Although'"),
                    new("Because the museum in {C} closed early, ___ visited the lakeside park instead.", "{S}", ["so {S}", "therefore {S}"], "Không dùng thừa 'so' khi câu đã có 'Because'"),
                    new("Even though the trail near {C} was steep, ___ reached the top before noon.", "{S}", ["but {S}", "however {S}"], "Đã dùng 'Even though' thì không thêm 'but' ở vế còn lại"),
                    new("Since the weather in {C} turned cold, ___ packed a thicker sweater.", "{S}", ["so {S}", "and so {S}"], "Đã dùng 'Since' (vì) thì không thêm 'so' ở mệnh đề chính"),
                    new("Although the local dish in {C} looked complex, ___ cooked a delicious meal.", "{S}", ["but {S}", "however {S}"], "Trong tiếng Anh chỉ dùng một liên từ nhượng bộ ('Although'), không ghép với 'but'")
                ],
                ContentLevel.B1 =>
                [
                    new("Although the branch budget in {C} was tight, ___ delivered the project on schedule.", "{S}", ["but {S}", "so {S}", "however {S}"], "Đã có 'Although' ở mệnh đề phụ thì không thêm 'but', 'so' hay 'however' ngay ở đầu mệnh đề chính"),
                    new("Because two suppliers in {C} missed the deadline, ___ arranged an alternative courier.", "{S}", ["so {S}", "therefore {S}", "and so {S}"], "Không ghép đồng thời 'Because' và 'so' trong cùng một câu phức"),
                    new("Even though customer traffic in {C} doubled overnight, ___ kept response times low.", "{S}", ["but {S}", "however {S}", "so {S}"], "Mệnh đề chính sau 'Even though' không bắt đầu bằng 'but', 'so' hay 'however'"),
                    new("Since the regional office in {C} moved downtown, ___ commutes by metro daily.", "{S}", ["so {S}", "therefore {S}", "as a result {S}"], "Đã có liên từ nguyên nhân 'Since' thì không lặp 'so'"),
                    new("Though the safety manual in {C} was lengthy, ___ checked every step carefully.", "{S}", ["but {S}", "so {S}", "however {S}"], "Không dùng liên từ kép 'Though ... but/so'")
                ],
                ContentLevel.B2 =>
                [
                    new("Although freight costs out of {C} rose sharply, ___ maintained stable retail prices.", "{S}", ["but {S}", "so {S}", "however {S}"], "Đã có 'Although' ở đầu câu thì mệnh đề chính không dùng 'but', 'so' hay 'however'"),
                    new("Because the legacy server in {C} failed twice, ___ accelerated the cloud migration.", "{S}", ["so {S}", "therefore {S}", "and so {S}"], "Không kết hợp 'Because' với 'so' trong cùng một câu"),
                    new("Even though the audit in {C} raised minor concerns, ___ secured unanimous board approval.", "{S}", ["but {S}", "however {S}", "so {S}"], "Không dùng thừa 'but', 'so' hay 'however' sau mệnh đề 'Even though'"),
                    new("As the regulatory timeline in {C} tightened, ___ expanded the compliance team.", "{S}", ["so {S}", "therefore {S}", "consequently {S}"], "Đã có liên từ 'As' (bởi vì) thì không thêm 'so' ở vế kết quả"),
                    new("Whereas competitors in {C} cut research budgets, ___ invested heavily in automation.", "{S}", ["but {S}", "however {S}", "so {S}"], "Đã dùng liên từ tương phản 'Whereas' thì không thêm 'but', 'so' hay 'however'")
                ],
                ContentLevel.C1 =>
                [
                    new("Although empirical support in {C} remained mixed, ___ defended the fiscal reform.", "{S}", ["but {S}", "so {S}", "however {S}"], "Không dùng liên từ kép 'Although ... but/so'"),
                    new("Because cross-border data rules in {C} diverged, ___ drafted a harmonized protocol.", "{S}", ["so {S}", "therefore {S}", "and so {S}"], "Không ghép 'Because' và 'so' trong cùng một câu phức"),
                    new("Even though coalition partners in {C} voiced doubts, ___ tabled the climate bill.", "{S}", ["but {S}", "however {S}", "so {S}"], "Sau mệnh đề 'Even though', vế chính bắt đầu trực tiếp bằng chủ ngữ, không thêm 'but', 'so' hay 'however'"),
                    new("Since archival evidence in {C} proved inconclusive, ___ commissioned a fresh survey.", "{S}", ["so {S}", "therefore {S}", "thus {S}"], "Không lặp 'so' khi câu đã có liên từ nguyên nhân 'Since'"),
                    new("Though public scrutiny in {C} was intense, ___ upheld strict evidentiary neutrality.", "{S}", ["but {S}", "so {S}", "however {S}"], "Không dùng đồng thời 'Though' và 'but/so'")
                ],
                ContentLevel.C2 =>
                [
                    new("Although sovereign yields in {C} fluctuated wildly, ___ resisted premature rate cuts.", "{S}", ["but {S}", "so {S}", "however {S}"], "Đã có 'Although' thì không thêm 'but', 'so' hay 'however' vào mệnh đề chính"),
                    new("Because statutory language in {C} remained opaque, ___ authored an exhaustive commentary.", "{S}", ["so {S}", "therefore {S}", "and so {S}"], "Không dùng liên từ kép 'Because ... so'"),
                    new("Even though appellate precedents in {C} conflicted, ___ forged a coherent doctrinal standard.", "{S}", ["but {S}", "however {S}", "so {S}"], "Mệnh đề chính sau 'Even though' không đi kèm 'but', 'so' hay 'however'"),
                    new("Since macroprudential buffers in {C} were thin, ___ urged immediate capital retention.", "{S}", ["so {S}", "therefore {S}", "consequently {S}"], "Không thêm 'so' khi mệnh đề phụ đã dùng 'Since'"),
                    new("Though the negotiations in {C} proved protracted, ___ preserved the arbitration annex.", "{S}", ["but {S}", "so {S}", "however {S}"], "Không dùng liên từ kép 'Though ... but/so'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"DBLC-{level}", contexts, items, (ctx, item, idx) =>
            {
                string subj = ctx.Subject;
                string subjLower = subj.StartsWith("The ", StringComparison.Ordinal) || subj.StartsWith("My ", StringComparison.Ordinal) || subj.StartsWith("Our ", StringComparison.Ordinal) || subj.StartsWith("Her ", StringComparison.Ordinal) || subj.StartsWith("His ", StringComparison.Ordinal)
                    ? RecipeHelpers.LowerFirst(subj)
                    : subj;

                string correct = item.Correct.Replace("{S}", subjLower, StringComparison.Ordinal);
                string[] distractors = item.Distractors.Select(d => d.Replace("{S}", subjLower, StringComparison.Ordinal)).ToArray();

                return new GeneratedSeedDraft(
                    $"DBLC-{level}-{idx:00}",
                    item.Template.Replace("{C}", ctx.City, StringComparison.Ordinal),
                    $"{item.RuleVi}; vì vậy vế chính bắt đầu trực tiếp bằng '{correct}'.",
                    correct,
                    distractors);
            });
        }
    }
}
