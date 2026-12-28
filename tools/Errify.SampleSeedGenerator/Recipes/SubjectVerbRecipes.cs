using Errify.QuestionBank.Domain.Enums;
using Errify.SampleSeedGenerator.Core;
using Errify.SampleSeedGenerator.Lexicon;

namespace Errify.SampleSeedGenerator.Recipes;

public static class SubjectVerbRecipes
{
    public static IReadOnlyList<IPatternRecipe> All() =>
    [
        new ThirdPersonSMissingRecipe(),
        new SubjectVerbPluralMismatchRecipe(),
        new CopulaBeMissingRecipe(),
        new ModalVerbConjugationRecipe()
    ];

    // 6. THIRD_PERSON_S_MISSING
    private sealed class ThirdPersonSMissingRecipe : IPatternRecipe
    {
        public string PatternCode => "THIRD_PERSON_S_MISSING";

        private sealed record Predicate(string Rest, string ThirdS, string BaseVerb, string IngVerb, string PastVerb, string Cue);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Predicate[] predicates = level switch
            {
                ContentLevel.A1 =>
                [
                    new("English for thirty minutes every evening.", "studies", "study", "studying", "studied", "'every evening'"),
                    new("a cup of hot tea before breakfast daily.", "drinks", "drink", "drinking", "drank", "'daily'"),
                    new("to work by bus from Monday to Friday.", "goes", "go", "going", "went", "'from Monday to Friday'"),
                    new("the guitar on Sunday afternoons.", "plays", "play", "playing", "played", "'on Sunday afternoons'"),
                    new("emails every morning at eight o'clock.", "checks", "check", "checking", "checked", "'every morning'")
                ],
                ContentLevel.A2 =>
                [
                    new("fresh vegetables at the local market every Saturday.", "buys", "buy", "buying", "bought", "'every Saturday'"),
                    new("the neighborhood library twice a week.", "visits", "visit", "visiting", "visited", "'twice a week'"),
                    new("clear notes during every training session.", "takes", "take", "taking", "took", "'during every training session'"),
                    new("dinner for the whole family on weekends.", "cooks", "cook", "cooking", "cooked", "'on weekends'"),
                    new("podcasts in English on the commute home.", "listens to", "listen to", "listening to", "listened to", "'on the commute home'")
                ],
                ContentLevel.B1 =>
                [
                    new("weekly progress summaries to the regional office every Friday.", "submits", "submit", "submitting", "submitted", "'every Friday'"),
                    new("every customer complaint within twenty-four hours.", "resolves", "resolve", "resolving", "resolved", "chính sách/quy trình thường lệ"),
                    new("the onboarding schedule for each incoming cohort.", "manages", "manage", "managing", "managed", "thói quen công việc hiện tại"),
                    new("technical diagrams clearly for non-specialist clients.", "explains", "explain", "explaining", "explained", "nhiệm vụ thường xuyên"),
                    new("careful records of all equipment maintenance.", "maintains", "maintain", "maintaining", "maintained", "sự thật ở hiện tại đơn")
                ],
                ContentLevel.B2 =>
                [
                    new("quarterly risk indicators before each board review.", "evaluates", "evaluate", "evaluating", "evaluated", "'before each board review'"),
                    new("cross-functional sprints across three time zones every week.", "coordinates", "coordinate", "coordinating", "coordinated", "'every week'"),
                    new("every vendor contract for data-privacy compliance.", "audits", "audit", "auditing", "audited", "quy trình thường kỳ"),
                    new("complex market trends into concise executive briefs.", "translates", "translate", "translating", "translated", "công việc định kỳ"),
                    new("emerging regulatory updates for the leadership team.", "monitors", "monitor", "monitoring", "monitored", "hiện tại đơn chỉ nhiệm vụ")
                ],
                ContentLevel.C1 =>
                [
                    new("empirical datasets from multiple longitudinal cohorts annually.", "synthesizes", "synthesize", "synthesizing", "synthesized", "'annually'"),
                    new("every policy draft against strict constitutional benchmarks.", "scrutinizes", "scrutinize", "scrutinizing", "scrutinized", "quy trình hiện tại đơn"),
                    new("constructive dialogue between rival parliamentary factions.", "facilitates", "facilitate", "facilitating", "facilitated", "vai trò thường trực"),
                    new("peer-reviewed submissions for methodological rigor.", "assesses", "assess", "assessing", "assessed", "chức năng định kỳ"),
                    new("bilateral trade negotiations whenever tariff disputes arise.", "mediates", "mediate", "mediating", "mediated", "'whenever tariff disputes arise'")
                ],
                ContentLevel.C2 =>
                [
                    new("macroprudential buffers whenever systemic leverage accelerates.", "calibrates", "calibrate", "calibrating", "calibrated", "'whenever systemic leverage accelerates'"),
                    new("divergent statutory precedents with remarkable analytical precision.", "reconciles", "reconcile", "reconciling", "reconciled", "hiện tại đơn mô tả năng lực chuyên môn"),
                    new("sovereign credit exposures across emerging bond markets continuously.", "appraises", "appraise", "appraising", "appraised", "'continuously'"),
                    new("interdisciplinary research agendas spanning epidemiology and ethics.", "spearheads", "spearhead", "spearheading", "spearheaded", "vai trò hiện tại"),
                    new("intricate econometric models for quarterly policy briefings.", "formulates", "formulate", "formulating", "formulated", "'for quarterly policy briefings'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            // Fix A2 "listens to" so it ends in 's' for P-3PS validator: replace with "enjoys"
            if (level == ContentLevel.A2)
            {
                predicates[4] = new("English podcasts on the daily commute home.", "enjoys", "enjoy", "enjoying", "enjoyed", "'on the daily commute home'");
            }

            return RecipeHelpers.CrossProduct($"3PS-{level}", subjects, predicates, (subj, p, idx) =>
            {
                string clarification = p.Rest.Contains("within twenty-four hours", StringComparison.OrdinalIgnoreCase)
                    ? " Lưu ý: 'within twenty-four hours' chỉ là thời hạn xử lý, không phải dấu hiệu thời gian của hiện tại đơn như always/every day/usually."
                    : string.Empty;

                return new GeneratedSeedDraft(
                    $"3PS-{level}-{idx:00}",
                    $"{subj} ___ {p.Rest}",
                    $"Chủ ngữ '{subj}' là ngôi thứ ba số ít ở thì hiện tại đơn ({p.Cue}), nên động từ phải chia đuôi '-s/-es' thành '{p.ThirdS}' thay vì '{p.BaseVerb}'.{clarification}",
                    p.ThirdS,
                    [p.BaseVerb, p.IngVerb, p.PastVerb]);
            });
        }
    }

    // 7. SUBJECT_VERB_PLURAL_MISMATCH
    private sealed class SubjectVerbPluralMismatchRecipe : IPatternRecipe
    {
        public string PatternCode => "SUBJECT_VERB_PLURAL_MISMATCH";

        private sealed record SubjectClause(string Subject, bool IsSingular, string HeadNoun);
        private sealed record VerbPair(string SingularVerb, string PluralVerb, string Rest, string Distractor3, string Distractor4);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            (SubjectClause[] subjects, VerbPair[] verbs) = level switch
            {
                ContentLevel.A1 => (
                    new SubjectClause[]
                    {
                        new("The box of apples", true, "box"),
                        new("The bag of oranges", true, "bag"),
                        new("The basket of books", true, "basket"),
                        new("The cup of noodles", true, "cup"),
                        new("The bottle of vitamins", true, "bottle"),
                        new("The boxes on the shelf", false, "boxes"),
                        new("The bags near the door", false, "bags"),
                        new("The books in this room", false, "books"),
                        new("The cups on the table", false, "cups"),
                        new("The bottles in the fridge", false, "bottles")
                    },
                    new VerbPair[]
                    {
                        new("is", "are", "very heavy today.", "be", "being"),
                        new("was", "were", "left in the hallway yesterday.", "been", "be"),
                        new("looks", "look", "clean and tidy right now.", "looking", "looked"),
                        new("belongs", "belong", "to the second-floor office.", "belonging", "belonged"),
                        new("needs", "need", "to be moved before noon.", "needing", "needed")
                    }),
                ContentLevel.A2 => (
                    new SubjectClause[]
                    {
                        new("The list of guest names", true, "list"),
                        new("The price of winter jackets", true, "price"),
                        new("The color of those curtains", true, "color"),
                        new("The schedule of morning trains", true, "schedule"),
                        new("The quality of local fruits", true, "quality"),
                        new("The students in the front row", false, "students"),
                        new("The prices at that market", false, "prices"),
                        new("The rooms on the top floor", false, "rooms"),
                        new("The trains to Da Nang", false, "trains"),
                        new("The shops along this street", false, "shops")
                    },
                    new VerbPair[]
                    {
                        new("is", "are", "updated every Monday morning.", "be", "being"),
                        new("has", "have", "changed since last winter.", "having", "had"),
                        new("seems", "seem", "quite reasonable this season.", "seeming", "seemed"),
                        new("was", "were", "checked by the staff yesterday.", "be", "been"),
                        new("remains", "remain", "easy to understand for visitors.", "remaining", "remained")
                    }),
                ContentLevel.B1 => (
                    new SubjectClause[]
                    {
                        new("The manager, along with two assistants,", true, "manager"),
                        new("The report on regional sales figures", true, "report"),
                        new("Each of the newly hired interns", true, "Each"),
                        new("The number of online subscribers", true, "The number"),
                        new("The collection of vintage photographs", true, "collection"),
                        new("A number of regional branches", false, "A number of branches"),
                        new("Both of the senior engineers", false, "Both"),
                        new("Several proposals from the design team", false, "proposals"),
                        new("The results of the customer survey", false, "results"),
                        new("Many details in the contract draft", false, "details")
                    },
                    new VerbPair[]
                    {
                        new("is", "are", "scheduled for review tomorrow afternoon.", "be", "being"),
                        new("has", "have", "received positive feedback from management.", "having", "been"),
                        new("was", "were", "highlighted during the quarterly briefing.", "be", "being"),
                        new("requires", "require", "careful verification before final approval.", "requiring", "required"),
                        new("shows", "show", "steady improvement over the past quarter.", "showing", "shown")
                    }),
                ContentLevel.B2 => (
                    new SubjectClause[]
                    {
                        new("Neither the director nor the lead analyst", true, "the lead analyst"),
                        new("The impact of rising logistics costs", true, "impact"),
                        new("Every one of the pilot factories", true, "Every one"),
                        new("The accuracy of automated translations", true, "accuracy"),
                        new("The scope of the proposed regulations", true, "scope"),
                        new("The findings of three independent audits", false, "findings"),
                        new("Both the CFO and the legal counsel", false, "Both ... and ..."),
                        new("Several clauses in the licensing agreement", false, "clauses"),
                        new("The criteria for scholarship selection", false, "criteria"),
                        new("Multiple indicators of market sentiment", false, "indicators")
                    },
                    new VerbPair[]
                    {
                        new("is", "are", "currently under scrutiny by the board.", "be", "being"),
                        new("has", "have", "prompted a comprehensive policy revision.", "having", "been"),
                        new("indicates", "indicate", "a measurable shift in operational risk.", "indicating", "indicated"),
                        new("remains", "remain", "central to the upcoming strategic roadmap.", "remaining", "remained"),
                        new("warrants", "warrant", "immediate attention from senior leadership.", "warranting", "warranted")
                    }),
                ContentLevel.C1 => (
                    new SubjectClause[]
                    {
                        new("The validity of those econometric projections", true, "validity"),
                        new("Not one of the parliamentary amendments", true, "Not one"),
                        new("The proliferation of synthetic media platforms", true, "proliferation"),
                        new("The integrity of cross-border clinical trials", true, "integrity"),
                        new("A series of unexpected supply shocks", true, "series"),
                        new("The implications of the appellate ruling", false, "implications"),
                        new("Recent breakthroughs in battery chemistry", false, "breakthroughs"),
                        new("The phenomena observed in deep-sea vents", false, "phenomena"),
                        new("Divergent interpretations of the treaty text", false, "interpretations"),
                        new("Competing priorities among coalition partners", false, "priorities")
                    },
                    new VerbPair[]
                    {
                        new("is", "are", "extensively debated in contemporary scholarship.", "be", "being"),
                        new("has", "have", "reshaped long-term regulatory expectations.", "having", "been"),
                        new("demonstrates", "demonstrate", "why transparent governance is indispensable.", "demonstrating", "demonstrated"),
                        new("poses", "pose", "complex challenges for multilateral oversight.", "posing", "posed"),
                        new("underscores", "underscore", "the urgency of coordinated institutional reform.", "underscoring", "underscored")
                    }),
                ContentLevel.C2 => (
                    new SubjectClause[]
                    {
                        new("The provenance of the disputed manuscripts", true, "provenance"),
                        new("The efficacy of countercyclical fiscal buffers", true, "efficacy"),
                        new("Neither the central bank nor its advisory council", true, "advisory council"),
                        new("The interplay of monetary and prudential tools", true, "interplay"),
                        new("Every facet of the bilateral arbitration clause", true, "Every facet"),
                        new("The empirical data from six longitudinal studies", false, "data"),
                        new("The ramifications of uncoordinated sovereign defaults", false, "ramifications"),
                        new("Structural asymmetries across regional labor markets", false, "asymmetries"),
                        new("The nuances of comparative constitutional doctrine", false, "nuances"),
                        new("Persistent divergences among macroeconomic models", false, "divergences")
                    },
                    new VerbPair[]
                    {
                        new("is", "are", "subject to rigorous peer interrogation.", "be", "being"),
                        new("has", "have", "elicited sharply contrasting policy prescriptions.", "having", "been"),
                        new("reflects", "reflect", "decades of cumulative institutional evolution.", "reflecting", "reflected"),
                        new("compels", "compel", "a fundamental reassessment of legacy assumptions.", "compelling", "compelled"),
                        new("illustrates", "illustrate", "how fragile equilibrium remains under stress.", "illustrating", "illustrated")
                    }),
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"SVPM-{level}", subjects, verbs, (s, v, idx) =>
            {
                string correct = s.IsSingular ? v.SingularVerb : v.PluralVerb;
                string wrongNum = s.IsSingular ? v.PluralVerb : v.SingularVerb;
                string numVi = s.IsSingular ? "số ít" : "số nhiều";
                return new GeneratedSeedDraft(
                    $"SVPM-{level}-{idx:00}",
                    $"{s.Subject} ___ {v.Rest}",
                    $"Danh từ trung tâm '{s.HeadNoun}' của chủ ngữ là {numVi}, nên động từ phải hòa hợp ở dạng {numVi} là '{correct}' thay vì '{wrongNum}'.",
                    correct,
                    [wrongNum, v.Distractor3, v.Distractor4]);
            });
        }
    }

    // 8. COPULA_BE_MISSING
    private sealed class CopulaBeMissingRecipe : IPatternRecipe
    {
        public string PatternCode => "COPULA_BE_MISSING";

        private sealed record Predicate(string AdjOrNoun, string CorrectBe, string[] Distractors, string TenseVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Predicate[] predicates = level switch
            {
                ContentLevel.A1 =>
                [
                    new("very happy with the test score today.", "is", ["(no verb)", "does"], "hiện tại đơn"),
                    new("tired after the long walk yesterday.", "was", ["(no verb)", "did"], "quá khứ đơn"),
                    new("a friendly doctor at the local clinic.", "is", ["(no verb)", "has"], "hiện tại đơn"),
                    new("ready for the morning class now.", "is", ["(no verb)", "do"], "hiện tại đơn"),
                    new("late for the school bus last Monday.", "was", ["(no verb)", "did"], "quá khứ đơn")
                ],
                ContentLevel.A2 =>
                [
                    new("excited about the weekend trip to Da Lat.", "is", ["(no verb)", "does"], "hiện tại đơn"),
                    new("surprised by the sudden rainstorm last night.", "was", ["(no verb)", "did"], "quá khứ đơn"),
                    new("proud of the team's clean design.", "is", ["(no verb)", "has"], "hiện tại đơn"),
                    new("absent from the workshop yesterday afternoon.", "was", ["(no verb)", "did"], "quá khứ đơn"),
                    new("an experienced tour guide in central Vietnam.", "is", ["(no verb)", "does"], "hiện tại đơn")
                ],
                ContentLevel.B1 =>
                [
                    new("responsible for coordinating the annual client conference.", "is", ["(no verb)", "does", "has"], "hiện tại đơn"),
                    new("confident that the new timetable will reduce delays.", "is", ["(no verb)", "does", "being"], "hiện tại đơn"),
                    new("delighted with the turnout at yesterday's exhibition.", "was", ["(no verb)", "did", "been"], "quá khứ đơn"),
                    new("aware of the updated safety guidelines in the lab.", "is", ["(no verb)", "does", "be"], "hiện tại đơn"),
                    new("reluctant to approve the budget without clear figures last week.", "was", ["(no verb)", "did", "being"], "quá khứ đơn")
                ],
                ContentLevel.B2 =>
                [
                    new("skeptical of projections that ignore seasonal fluctuations.", "is", ["(no verb)", "does", "being"], "hiện tại đơn"),
                    new("instrumental in launching the regional sustainability initiative last year.", "was", ["(no verb)", "did", "been"], "quá khứ đơn"),
                    new("fluent in both regulatory compliance and financial modeling.", "is", ["(no verb)", "has", "be"], "hiện tại đơn"),
                    new("adamant that customer privacy must remain non-negotiable.", "is", ["(no verb)", "does", "being"], "hiện tại đơn"),
                    new("unavailable for comment during last Thursday's press briefing.", "was", ["(no verb)", "did", "be"], "quá khứ đơn")
                ],
                ContentLevel.C1 =>
                [
                    new("cognizant of the geopolitical sensitivities surrounding the accord.", "is", ["(no verb)", "does", "being"], "hiện tại đơn"),
                    new("unequivocal in rejecting the flawed methodology during the 2023 hearing.", "was", ["(no verb)", "did", "been"], "quá khứ đơn"),
                    new("a leading authority on comparative environmental governance.", "is", ["(no verb)", "has", "be"], "hiện tại đơn"),
                    new("meticulous in documenting every chain-of-custody procedure.", "is", ["(no verb)", "does", "being"], "hiện tại đơn"),
                    new("outspoken about fiscal transparency throughout the previous term.", "was", ["(no verb)", "did", "be"], "quá khứ đơn")
                ],
                ContentLevel.C2 =>
                [
                    new("conversant with the subtleties of sovereign debt restructuring.", "is", ["(no verb)", "does", "being"], "hiện tại đơn"),
                    new("steadfast in defending judicial autonomy during the 2021 crisis.", "was", ["(no verb)", "did", "been"], "quá khứ đơn"),
                    new("circumspect about extrapolating short-term anomalies into secular trends.", "is", ["(no verb)", "does", "be"], "hiện tại đơn"),
                    new("an incisive critic of procyclical regulatory frameworks.", "is", ["(no verb)", "has", "being"], "hiện tại đơn"),
                    new("unyielding on methodological rigor throughout the peer-review process last year.", "was", ["(no verb)", "did", "be"], "quá khứ đơn")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"COPL-{level}", subjects, predicates, (subj, p, idx) =>
                new GeneratedSeedDraft(
                    $"COPL-{level}-{idx:00}",
                    $"{subj} ___ {p.AdjOrNoun}",
                    $"Tiếng Anh bắt buộc có động từ nối to-be trước tính từ hoặc danh từ vị ngữ; với chủ ngữ số ít '{subj}' ở {p.TenseVi}, cần điền '{p.CorrectBe}'.",
                    p.CorrectBe,
                    p.Distractors));
        }
    }

    // 9. MODAL_VERB_CONJUGATION_ERROR
    private sealed class ModalVerbConjugationRecipe : IPatternRecipe
    {
        public string PatternCode => "MODAL_VERB_CONJUGATION_ERROR";

        private sealed record Predicate(string Modal, string BaseVerb, string Rest, string[] Distractors);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Predicate[] predicates = level switch
            {
                ContentLevel.A1 =>
                [
                    new("can", "swim", "very well in the pool.", ["swims", "to swim"]),
                    new("must", "wear", "a helmet on the motorbike.", ["wears", "wearing"]),
                    new("should", "drink", "more water every day.", ["drinks", "to drink"]),
                    new("can", "speak", "both English and Vietnamese.", ["speaks", "speaking"]),
                    new("may", "open", "the classroom window now.", ["opens", "to open"])
                ],
                ContentLevel.A2 =>
                [
                    new("should", "bring", "an umbrella because the sky is dark.", ["brings", "to bring"]),
                    new("could", "finish", "the assignment before five o'clock.", ["finished", "finishing"]),
                    new("must", "show", "a student card at the library gate.", ["shows", "to show"]),
                    new("might", "visit", "the night market after dinner.", ["visits", "visiting"]),
                    new("can", "repair", "a flat bicycle tire in ten minutes.", ["repairs", "to repair"])
                ],
                ContentLevel.B1 =>
                [
                    new("should", "review", "the contract carefully before signing it.", ["reviews", "to review", "reviewing"]),
                    new("must", "notify", "the human resources office two weeks in advance.", ["notifies", "to notify", "notified"]),
                    new("could", "attend", "the regional summit if the flight arrives on time.", ["attends", "to attend", "attending"]),
                    new("might", "postpone", "the outdoor workshop due to heavy rain.", ["postpones", "to postpone", "postponed"]),
                    new("can", "customize", "the dashboard layout for each department.", ["customizes", "to customize", "customizing"])
                ],
                ContentLevel.B2 =>
                [
                    new("must", "disclose", "any potential conflict of interest prior to voting.", ["discloses", "to disclose", "disclosing"]),
                    new("should", "allocate", "sufficient contingency funds for supply disruptions.", ["allocates", "to allocate", "allocated"]),
                    new("could", "streamline", "the approval workflow through targeted automation.", ["streamlines", "to streamline", "streamlining"]),
                    new("may", "request", "an independent audit whenever discrepancies emerge.", ["requests", "to request", "requested"]),
                    new("might", "reconsider", "the expansion timeline if borrowing costs climb.", ["reconsiders", "to reconsider", "reconsidering"])
                ],
                ContentLevel.C1 =>
                [
                    new("must", "uphold", "strict evidentiary standards throughout the inquiry.", ["upholds", "to uphold", "upholding"]),
                    new("should", "scrutinize", "the underlying assumptions before endorsing the forecast.", ["scrutinizes", "to scrutinize", "scrutinized"]),
                    new("could", "mitigate", "systemic exposure by diversifying sovereign holdings.", ["mitigates", "to mitigate", "mitigating"]),
                    new("may", "invoke", "the safeguard clause under extraordinary market stress.", ["invokes", "to invoke", "invoked"]),
                    new("might", "convene", "an emergency plenary session if negotiations stall.", ["convenes", "to convene", "convening"])
                ],
                ContentLevel.C2 =>
                [
                    new("must", "reconcile", "competing statutory mandates without eroding public trust.", ["reconciles", "to reconcile", "reconciling"]),
                    new("should", "calibrate", "macroprudential instruments ahead of credit overheating.", ["calibrates", "to calibrate", "calibrated"]),
                    new("could", "elucidate", "the doctrinal tension in a concise concurring opinion.", ["elucidates", "to elucidate", "elucidating"]),
                    new("may", "promulgate", "interim guidelines pending formal legislative ratification.", ["promulgates", "to promulgate", "promulgated"]),
                    new("might", "forestall", "contagion through timely cross-border liquidity swaps.", ["forestalls", "to forestall", "forestalling"])
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"MODL-{level}", subjects, predicates, (subj, p, idx) =>
                new GeneratedSeedDraft(
                    $"MODL-{level}-{idx:00}",
                    $"{subj} {p.Modal} ___ {p.Rest}",
                    $"Sau động từ khuyết thiếu '{p.Modal}', động từ chính luôn ở dạng nguyên mẫu không 'to', không chia '-s/-ed/-ing'; vì vậy chọn '{p.BaseVerb}'.",
                    p.BaseVerb,
                    p.Distractors));
        }
    }
}
