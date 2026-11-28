using Errify.QuestionBank.Domain.Enums;
using Errify.SampleSeedGenerator.Core;
using Errify.SampleSeedGenerator.Lexicon;

namespace Errify.SampleSeedGenerator.Recipes;

public static class VerbPatternsRecipes
{
    public static IReadOnlyList<IPatternRecipe> All() =>
    [
        new GerundVsInfinitiveRecipe(),
        new PrepositionFollowedByBareVerbRecipe(),
        new CausativeBareVsToInfinitiveRecipe()
    ];

    // 25. GERUND_VS_INFINITIVE_ERROR
    private sealed class GerundVsInfinitiveRecipe : IPatternRecipe
    {
        public string PatternCode => "GERUND_VS_INFINITIVE_ERROR";

        private sealed record Item(string MainVerb, string Correct, string Rest, string[] Distractors, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("enjoys", "reading", "short stories before bed.", ["to read", "read"], "Sau 'enjoy' bắt buộc dùng danh động từ V-ing ('reading')"),
                    new("decided", "to buy", "a blue umbrella yesterday.", ["buying", "buy"], "Sau 'decide' bắt buộc dùng động từ nguyên mẫu có 'to' ('to buy')"),
                    new("finished", "cleaning", "the study desk an hour ago.", ["to clean", "clean"], "Sau 'finish' bắt buộc dùng V-ing ('cleaning')"),
                    new("wants", "to visit", "Da Nang next summer.", ["visiting", "visit"], "Sau 'want' bắt buộc dùng 'to + V' ('to visit')"),
                    new("avoids", "drinking", "sweet soda late at night.", ["to drink", "drink"], "Sau 'avoid' luôn dùng V-ing ('drinking')")
                ],
                ContentLevel.A2 =>
                [
                    new("suggested", "taking", "the early train to Hue.", ["to take", "take"], "Sau 'suggest' dùng V-ing ('taking'), không dùng 'to take'"),
                    new("promised", "to call", "home right after landing.", ["calling", "call"], "Sau 'promise' bắt buộc dùng 'to + V' ('to call')"),
                    new("keeps", "practicing", "English pronunciation every morning.", ["to practice", "practice"], "Sau 'keep' (tiếp tục làm gì) dùng V-ing ('practicing')"),
                    new("agreed", "to help", "the neighbors move the boxes.", ["helping", "help"], "Sau 'agree' bắt buộc dùng 'to + V' ('to help')"),
                    new("misses", "walking", "along the riverside at sunset.", ["to walk", "walk"], "Sau 'miss' luôn dùng V-ing ('walking')")
                ],
                ContentLevel.B1 =>
                [
                    new("considered", "relocating", "the warehouse closer to the port.", ["to relocate", "relocate", "relocated"], "Sau 'consider' bắt buộc dùng V-ing ('relocating')"),
                    new("refused", "to sign", "the contract without legal review.", ["signing", "sign", "signed"], "Sau 'refuse' bắt buộc dùng 'to + V' ('to sign')"),
                    new("postponed", "launching", "the mobile update until Friday.", ["to launch", "launch", "launched"], "Sau 'postpone' luôn dùng V-ing ('launching')"),
                    new("managed", "to resolve", "every customer ticket before noon.", ["resolving", "resolve", "resolved"], "Sau 'manage' bắt buộc dùng 'to + V' ('to resolve')"),
                    new("admitted", "forgetting", "to attach the budget spreadsheet.", ["to forget", "forget", "forgotten"], "Sau 'admit' dùng danh động từ V-ing ('forgetting')")
                ],
                ContentLevel.B2 =>
                [
                    new("recommended", "conducting", "an external security audit first.", ["to conduct", "conduct", "conducted"], "Sau 'recommend' không có tân ngữ trực tiếp thì dùng V-ing ('conducting')"),
                    new("declined", "to comment", "on the pending merger talks.", ["commenting", "comment", "commented"], "Sau 'decline' bắt buộc dùng 'to + V' ('to comment')"),
                    new("risked", "losing", "key accounts by delaying the patch.", ["to lose", "lose", "lost"], "Sau 'risk' luôn dùng V-ing ('losing')"),
                    new("endeavored", "to streamline", "the regional procurement workflow.", ["streamlining", "streamline", "streamlined"], "Sau 'endeavor' bắt buộc dùng 'to + V' ('to streamline')"),
                    new("resisted", "lowering", "quality benchmarks during peak demand.", ["to lower", "lower", "lowered"], "Sau 'resist' dùng danh động từ V-ing ('lowering')")
                ],
                ContentLevel.C1 =>
                [
                    new("contemplated", "withdrawing", "the draft directive for further study.", ["to withdraw", "withdraw", "withdrawn"], "Sau 'contemplate' bắt buộc dùng V-ing ('withdrawing')"),
                    new("pledged", "to uphold", "strict evidentiary transparency.", ["upholding", "uphold", "upheld"], "Sau 'pledge' bắt buộc dùng 'to + V' ('to uphold')"),
                    new("deferred", "implementing", "the carbon levy until next fiscal year.", ["to implement", "implement", "implemented"], "Sau 'defer' luôn dùng V-ing ('implementing')"),
                    new("strove", "to reconcile", "divergent parliamentary amendments.", ["reconciling", "reconcile", "reconciled"], "Sau 'strive' bắt buộc dùng 'to + V' ('to reconcile')"),
                    new("justified", "restricting", "unverified automated scoring tools.", ["to restrict", "restrict", "restricted"], "Sau 'justify' dùng danh động từ V-ing ('restricting')")
                ],
                ContentLevel.C2 =>
                [
                    new("eschewed", "relying", "on procyclical credit forecasts.", ["to rely", "rely", "relied"], "Sau 'eschew' bắt buộc dùng danh động từ V-ing ('relying')"),
                    new("resolved", "to safeguard", "central bank operational autonomy.", ["safeguarding", "safeguard", "safeguarded"], "Sau 'resolve' (quyết tâm làm gì) dùng 'to + V' ('to safeguard')"),
                    new("advocated", "reforming", "sovereign debt arbitration norms.", ["to reform", "reform", "reformed"], "Sau 'advocate' dùng danh động từ V-ing ('reforming')"),
                    new("undertakes", "to elucidate", "the statutory ambiguity in writing.", ["elucidating", "elucidate", "elucidated"], "Sau 'undertake' bắt buộc dùng 'to + V' ('to elucidate')"),
                    new("forbore", "commenting", "on sub judice appellate proceedings.", ["to comment", "comment", "commented"], "Ở cấu trúc 'forbear + V-ing', đáp án đúng là 'commenting'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"GRND-{level}", subjects, items, (subj, item, idx) =>
                new GeneratedSeedDraft(
                    $"GRND-{level}-{idx:00}",
                    $"{subj} {item.MainVerb} ___ {item.Rest}",
                    $"{item.RuleVi}; vì vậy đáp án đúng là '{item.Correct}'.",
                    item.Correct,
                    item.Distractors));
        }
    }

    // 26. PREPOSITION_FOLLOWED_BY_BARE_VERB
    private sealed class PrepositionFollowedByBareVerbRecipe : IPatternRecipe
    {
        public string PatternCode => "PREPOSITION_FOLLOWED_BY_BARE_VERB";

        private sealed record Item(string BeforeBlank, string Gerund, string Rest, string[] Distractors, string PrepCue);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("is good at", "drawing", "simple maps for tourists.", ["draw", "to draw"], "'at'"),
                    new("left without", "saying", "goodbye to anyone.", ["say", "to say"], "'without'"),
                    new("is interested in", "learning", "how to cook pho.", ["learn", "to learn"], "'in'"),
                    new("thanked us for", "helping", "with the heavy bags.", ["help", "to help"], "'for'"),
                    new("always washes hands before", "eating", "dinner.", ["eat", "to eat"], "'before'")
                ],
                ContentLevel.A2 =>
                [
                    new("looks forward to", "meeting", "the new classmates tomorrow.", ["meet", "to meet"], "'to' trong cụm 'look forward to'"),
                    new("apologized for", "arriving", "late to the morning workshop.", ["arrive", "to arrive"], "'for'"),
                    new("thought about", "buying", "a faster bicycle next month.", ["buy", "to buy"], "'about'"),
                    new("improved English by", "listening", "to daily news podcasts.", ["listen", "to listen"], "'by'"),
                    new("insisted on", "paying", "for everyone's coffee.", ["pay", "to pay"], "'on'")
                ],
                ContentLevel.B1 =>
                [
                    new("is responsible for", "coordinating", "the regional training calendar.", ["coordinate", "to coordinate", "coordinated"], "'for'"),
                    new("succeeded in", "reducing", "packaging waste by twenty percent.", ["reduce", "to reduce", "reduced"], "'in'"),
                    new("is used to", "working", "under tight weekly deadlines.", ["work", "to work", "worked"], "'to' trong cấu trúc 'be used to'"),
                    new("decided against", "expanding", "the warehouse before autumn.", ["expand", "to expand", "expanded"], "'against'"),
                    new("concentrated on", "improving", "customer response times.", ["improve", "to improve", "improved"], "'on'")
                ],
                ContentLevel.B2 =>
                [
                    new("is committed to", "achieving", "net-zero logistics by 2030.", ["achieve", "to achieve", "achieved"], "'to' trong 'be committed to'"),
                    new("refrained from", "disclosing", "preliminary audit numbers.", ["disclose", "to disclose", "disclosed"], "'from'"),
                    new("specializes in", "designing", "fault-tolerant cloud platforms.", ["design", "to design", "designed"], "'in'"),
                    new("objected to", "outsourcing", "core quality inspections.", ["outsource", "to outsource", "outsourced"], "'to' trong 'object to'"),
                    new("persisted in", "verifying", "every supplier's credentials.", ["verify", "to verify", "verified"], "'in'")
                ],
                ContentLevel.C1 =>
                [
                    new("is dedicated to", "fostering", "evidence-based municipal policy.", ["foster", "to foster", "fostered"], "'to' trong 'be dedicated to'"),
                    new("abstained from", "endorsing", "the contested tariff schedule.", ["endorse", "to endorse", "endorsed"], "'from'"),
                    new("expressed reservations about", "deploying", "opaque scoring algorithms.", ["deploy", "to deploy", "deployed"], "'about'"),
                    new("was instrumental in", "drafting", "the bilateral climate charter.", ["draft", "to draft", "drafted"], "'in'"),
                    new("cautioned against", "overestimating", "short-term productivity gains.", ["overestimate", "to overestimate", "overestimated"], "'against'")
                ],
                ContentLevel.C2 =>
                [
                    new("is averse to", "compromising", "central bank independence.", ["compromise", "to compromise", "compromised"], "'to' trong 'be averse to'"),
                    new("desisted from", "litigating", "after sovereign creditors settled.", ["litigate", "to litigate", "litigated"], "'from'"),
                    new("came close to", "overturning", "a century-old appellate precedent.", ["overturn", "to overturn", "overturned"], "'to' trong 'come close to'"),
                    new("succeeded by", "reconciling", "divergent constitutional doctrines.", ["reconcile", "to reconcile", "reconciled"], "'by'"),
                    new("remained steadfast in", "upholding", "stringent prudential benchmarks.", ["uphold", "to uphold", "upheld"], "'in'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"PBVB-{level}", subjects, items, (subj, item, idx) =>
                new GeneratedSeedDraft(
                    $"PBVB-{level}-{idx:00}",
                    $"{subj} {item.BeforeBlank} ___ {item.Rest}",
                    $"Sau giới từ {item.PrepCue}, động từ bắt buộc chuyển sang dạng danh động từ V-ing là '{item.Gerund}', không dùng động từ nguyên mẫu.",
                    item.Gerund,
                    item.Distractors));
        }
    }

    // 27. CAUSATIVE_BARE_VS_TO_INFINITIVE
    private sealed class CausativeBareVsToInfinitiveRecipe : IPatternRecipe
    {
        public string PatternCode => "CAUSATIVE_BARE_VS_TO_INFINITIVE";

        private sealed record Item(string BeforeBlank, string Correct, string Rest, string[] Distractors, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("made the students", "rewrite", "the short paragraph neatly.", ["to rewrite", "rewriting"], "Cấu trúc 'make + O + V nguyên mẫu không to' nên chọn 'rewrite'"),
                    new("let the children", "play", "outside before dinner.", ["to play", "playing"], "Cấu trúc 'let + O + V nguyên mẫu không to' nên chọn 'play'"),
                    new("asked a friend", "to carry", "the extra water bottles.", ["carry", "carrying"], "Cấu trúc 'ask + O + to-V' bắt buộc có 'to', chọn 'to carry'"),
                    new("told the class", "to open", "their workbooks to page ten.", ["open", "opening"], "Cấu trúc 'tell + O + to-V' cần 'to open'"),
                    new("let us", "borrow", "the classroom dictionary today.", ["to borrow", "borrowing"], "Sau 'let + tân ngữ' dùng động từ nguyên mẫu không 'to' là 'borrow'")
                ],
                ContentLevel.A2 =>
                [
                    new("allowed the guests", "to use", "the quiet garden lounge.", ["use", "using"], "Cấu trúc 'allow + O + to-V' bắt buộc có 'to' nên chọn 'to use'"),
                    new("made everyone", "laugh", "with a clever travel story.", ["to laugh", "laughing"], "Sau 'make + tân ngữ' dùng động từ nguyên mẫu không 'to' là 'laugh'"),
                    new("reminded the team", "to lock", "the side gate at night.", ["lock", "locking"], "Cấu trúc 'remind + O + to-V' cần 'to lock'"),
                    new("let the intern", "join", "the weekly planning call.", ["to join", "joining"], "Sau 'let + tân ngữ' dùng V nguyên mẫu không 'to' là 'join'"),
                    new("encouraged us", "to practice", "speaking English daily.", ["practice", "practicing"], "Cấu trúc 'encourage + O + to-V' bắt buộc có 'to', chọn 'to practice'")
                ],
                ContentLevel.B1 =>
                [
                    new("had the technician", "inspect", "the backup generator yesterday.", ["to inspect", "inspecting", "inspected"], "Thể sai khiến chủ động 'have + người + V nguyên mẫu không to' nên chọn 'inspect'"),
                    new("got the supplier", "to replace", "the damaged shipment promptly.", ["replace", "replacing", "replaced"], "Thể sai khiến chủ động 'get + người + to-V' bắt buộc có 'to', chọn 'to replace'"),
                    new("made the analysts", "verify", "every figure in the appendix.", ["to verify", "verifying", "verified"], "Sau 'make + O' ở thể chủ động dùng V nguyên mẫu không 'to' là 'verify'"),
                    new("permitted the staff", "to work", "remotely during the storm.", ["work", "working", "worked"], "Cấu trúc 'permit + O + to-V' yêu cầu 'to work'"),
                    new("let the designers", "test", "two new navigation layouts.", ["to test", "testing", "tested"], "Sau 'let + O' dùng V nguyên mẫu không 'to' là 'test'")
                ],
                ContentLevel.B2 =>
                [
                    new("had the legal team", "draft", "a stricter non-disclosure clause.", ["to draft", "drafting", "drafted"], "Cấu trúc sai khiến 'have + người + V nguyên mẫu không to' cho ra 'draft'"),
                    new("persuaded the board", "to allocate", "additional funds for cybersecurity.", ["allocate", "allocating", "allocated"], "Cấu trúc 'persuade + O + to-V' bắt buộc dùng 'to allocate'"),
                    new("enabled the branch", "to cut", "order processing times in half.", ["cut", "cutting", "cuts"], "Cấu trúc 'enable + O + to-V' yêu cầu 'to cut'"),
                    new("made the contractors", "revise", "the safety blueprint immediately.", ["to revise", "revising", "revised"], "Sau 'make + O' chủ động chỉ dùng V nguyên mẫu không 'to' là 'revise'"),
                    new("got the auditors", "to examine", "every cross-border invoice.", ["examine", "examining", "examined"], "Cấu trúc 'get + người + to-V' bắt buộc có 'to', chọn 'to examine'")
                ],
                ContentLevel.C1 =>
                [
                    new("compelled the agency", "to disclose", "its internal scoring criteria.", ["disclose", "disclosing", "disclosed"], "Cấu trúc 'compel + O + to-V' bắt buộc dùng 'to disclose'"),
                    new("had the secretariat", "circulate", "the amended treaty before noon.", ["to circulate", "circulating", "circulated"], "Cấu trúc 'have + người/cơ quan + V nguyên mẫu không to' chọn 'circulate'"),
                    new("made the witnesses", "clarify", "the timeline under oath.", ["to clarify", "clarifying", "clarified"], "Sau 'make + O' chủ động dùng nguyên mẫu không 'to' là 'clarify'"),
                    new("authorized the panel", "to subpoena", "additional financial records.", ["subpoena", "subpoenaing", "subpoenaed"], "Cấu trúc 'authorize + O + to-V' yêu cầu 'to subpoena'"),
                    new("got the coalition", "to endorse", "an independent oversight charter.", ["endorse", "endorsing", "endorsed"], "Cấu trúc 'get + O + to-V' bắt buộc có 'to', chọn 'to endorse'")
                ],
                ContentLevel.C2 =>
                [
                    new("had the actuaries", "recalibrate", "the sovereign stress scenarios.", ["to recalibrate", "recalibrating", "recalibrated"], "Thể sai khiến 'have + người + V nguyên mẫu không to' chọn 'recalibrate'"),
                    new("obliged the lenders", "to maintain", "countercyclical liquidity reserves.", ["maintain", "maintaining", "maintained"], "Cấu trúc 'oblige + O + to-V' bắt buộc dùng 'to maintain'"),
                    new("let the tribunal", "deliberate", "without executive interference.", ["to deliberate", "deliberating", "deliberated"], "Sau 'let + O' dùng V nguyên mẫu không 'to' là 'deliberate'"),
                    new("induced the signatories", "to ratify", "the binding arbitration annex.", ["ratify", "ratifying", "ratified"], "Cấu trúc 'induce + O + to-V' yêu cầu 'to ratify'"),
                    new("made the negotiators", "reconsider", "the sunset clause overnight.", ["to reconsider", "reconsidering", "reconsidered"], "Sau 'make + O' chủ động dùng V nguyên mẫu không 'to' là 'reconsider'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"CAUS-{level}", subjects, items, (subj, item, idx) =>
                new GeneratedSeedDraft(
                    $"CAUS-{level}-{idx:00}",
                    $"{subj} {item.BeforeBlank} ___ {item.Rest}",
                    $"{item.RuleVi}.",
                    item.Correct,
                    item.Distractors));
        }
    }
}
