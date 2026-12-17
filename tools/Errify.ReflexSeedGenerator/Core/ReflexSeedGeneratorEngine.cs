using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.ReflexSeedGenerator.Lexicon;

namespace Errify.ReflexSeedGenerator.Core;

public sealed record ReflexSeedItem(
    string SentenceTemplate,
    string BaseVerb,
    string CorrectAnswer,
    string SignalTag,
    string TenseGroup,
    string RuleVi,
    bool IsIrregular,
    string ExternalKey);

public sealed record TenseGenerationSpec(
    ReflexTenseGroup TenseGroup,
    string FileName,
    string KeyPrefix,
    IReadOnlyList<string> SignalTags,
    bool RequiresContinuousSupport,
    bool UsesPastOrParticipleForm,
    Func<SubjectEntry, VerbAction, string> Conjugate,
    Func<SubjectEntry, VerbAction, string, string, string> BuildRuleVi);

public static class ReflexSeedGeneratorEngine
{
    public const int TargetCountPerTense = 1000;

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static IReadOnlyList<TenseGenerationSpec> Specs { get; } =
    [
        new(
            ReflexTenseGroup.PresentSimple,
            "01-present-simple.json",
            "PRES-SIMPLE",
            ["every day", "usually", "always", "often", "every Monday", "on weekends", "twice a week", "every morning", "regularly", "in the evening"],
            RequiresContinuousSupport: false,
            UsesPastOrParticipleForm: false,
            (subj, act) => subj.IsThirdPersonSingular ? act.ThirdPersonS : act.BaseVerb,
            (subj, _, sig, ans) => subj.IsThirdPersonSingular
                ? $"{sig} + {subj.Text} (ngôi 3 số ít) → V-s/es ({ans})"
                : $"{sig} + {subj.Text} → V nguyên mẫu ({ans})"),

        new(
            ReflexTenseGroup.PresentContinuous,
            "02-present-continuous.json",
            "PRES-CONT",
            ["right now", "at the moment", "today", "this week", "currently", "these days", "at present", "this afternoon", "at the present time", "now"],
            RequiresContinuousSupport: true,
            UsesPastOrParticipleForm: false,
            (subj, act) => subj.IsFirstPersonSingular
                ? $"am {act.PresentParticiple}"
                : subj.IsThirdPersonSingular
                    ? $"is {act.PresentParticiple}"
                    : $"are {act.PresentParticiple}",
            (subj, _, sig, ans) => $"{sig} + {subj.Text} → hiện tại tiếp diễn ({ans})"),

        new(
            ReflexTenseGroup.PresentPerfect,
            "03-present-perfect.json",
            "PRES-PERF",
            ["already", "twice this week", "recently", "so far", "since 2022", "for three years", "lately", "many times", "this month", "up to now"],
            RequiresContinuousSupport: false,
            UsesPastOrParticipleForm: true,
            (subj, act) => subj.IsThirdPersonSingular ? $"has {act.PastParticiple}" : $"have {act.PastParticiple}",
            (subj, act, sig, ans) => act.IsIrregular
                ? $"{sig} + {subj.Text} → hiện tại hoàn thành bất quy tắc ({ans})"
                : $"{sig} + {subj.Text} → has/have + V-ed ({ans})"),

        new(
            ReflexTenseGroup.PresentPerfectContinuous,
            "04-present-perfect-continuous.json",
            "PRES-PERF-CONT",
            ["for two hours", "since morning", "all day", "for months", "lately", "since 9 a.m.", "recently", "for weeks", "all morning", "since Monday"],
            RequiresContinuousSupport: true,
            UsesPastOrParticipleForm: false,
            (subj, act) => subj.IsThirdPersonSingular ? $"has been {act.PresentParticiple}" : $"have been {act.PresentParticiple}",
            (subj, _, sig, ans) => $"{sig} + {subj.Text} → has/have been + V-ing ({ans})"),

        new(
            ReflexTenseGroup.PastSimple,
            "05-past-simple.json",
            "PAST-SIMPLE",
            ["yesterday", "last night", "last week", "two days ago", "last month", "in 2023", "this morning", "last Friday", "an hour ago", "last weekend"],
            RequiresContinuousSupport: false,
            UsesPastOrParticipleForm: true,
            (_, act) => act.PastSimple,
            (_, act, sig, ans) => act.IsIrregular
                ? $"{sig} → quá khứ đơn bất quy tắc ({act.BaseVerb} → {ans})"
                : $"{sig} → quá khứ đơn V-ed ({ans})"),

        new(
            ReflexTenseGroup.PastContinuous,
            "06-past-continuous.json",
            "PAST-CONT",
            ["at 8 p.m. yesterday", "at this time yesterday", "all morning yesterday", "at 10 a.m. last Monday", "at noon yesterday", "when the phone rang", "while it was raining", "at that moment yesterday", "all afternoon yesterday", "at 7 a.m. today"],
            RequiresContinuousSupport: true,
            UsesPastOrParticipleForm: false,
            (subj, act) => (subj.IsFirstPersonSingular || subj.IsThirdPersonSingular)
                ? $"was {act.PresentParticiple}"
                : $"were {act.PresentParticiple}",
            (subj, _, sig, ans) => $"{sig} + {subj.Text} → quá khứ tiếp diễn ({ans})"),

        new(
            ReflexTenseGroup.PastPerfect,
            "07-past-perfect.json",
            "PAST-PERF",
            ["before the meeting started", "before I arrived", "by 5 p.m. yesterday", "by the end of last year", "before we had dinner yesterday", "by the time you called", "by noon yesterday", "by last month", "before the deadline passed", "before the team left yesterday"],
            RequiresContinuousSupport: false,
            UsesPastOrParticipleForm: true,
            (_, act) => $"had {act.PastParticiple}",
            (_, act, sig, ans) => act.IsIrregular
                ? $"{sig} → quá khứ hoàn thành bất quy tắc ({ans})"
                : $"{sig} → had + V-ed ({ans})"),

        new(
            ReflexTenseGroup.PastPerfectContinuous,
            "08-past-perfect-continuous.json",
            "PAST-PERF-CONT",
            ["for two hours before the meeting", "all morning before noon", "for years before 2023", "since 8 a.m. before lunch", "for weeks before the launch", "for months before moving", "all week before Friday", "for an hour before arriving", "since Monday before the audit", "for a long time before that"],
            RequiresContinuousSupport: true,
            UsesPastOrParticipleForm: false,
            (_, act) => $"had been {act.PresentParticiple}",
            (_, _, sig, ans) => $"{sig} → had been + V-ing ({ans})"),

        new(
            ReflexTenseGroup.FutureSimple,
            "09-future-simple.json",
            "FUT-SIMPLE",
            ["tomorrow", "next week", "next month", "soon", "tonight", "in two days", "next Monday", "later today", "this weekend", "next year"],
            RequiresContinuousSupport: false,
            UsesPastOrParticipleForm: false,
            (_, act) => $"will {act.BaseVerb}",
            (_, _, sig, ans) => $"{sig} → tương lai đơn will + V ({ans})"),

        new(
            ReflexTenseGroup.FutureContinuous,
            "10-future-continuous.json",
            "FUT-CONT",
            ["at 9 a.m. tomorrow", "at this time next week", "all morning tomorrow", "at 8 p.m. tonight", "at noon next Monday", "this time tomorrow", "at 3 p.m. on Friday", "all afternoon tomorrow", "during the flight tomorrow", "at 10 a.m. next Tuesday"],
            RequiresContinuousSupport: true,
            UsesPastOrParticipleForm: false,
            (_, act) => $"will be {act.PresentParticiple}",
            (_, _, sig, ans) => $"{sig} → tương lai tiếp diễn will be + V-ing ({ans})"),

        new(
            ReflexTenseGroup.FuturePerfect,
            "11-future-perfect.json",
            "FUT-PERF",
            ["by tomorrow evening", "by next Friday", "by the end of this month", "before 5 p.m. tomorrow", "by next year", "before the meeting tomorrow", "by noon next Monday", "by the end of the week", "before you arrive tomorrow", "by 2028"],
            RequiresContinuousSupport: false,
            UsesPastOrParticipleForm: true,
            (_, act) => $"will have {act.PastParticiple}",
            (_, act, sig, ans) => act.IsIrregular
                ? $"{sig} → tương lai hoàn thành bất quy tắc ({ans})"
                : $"{sig} → will have + V-ed ({ans})"),

        new(
            ReflexTenseGroup.FuturePerfectContinuous,
            "12-future-perfect-continuous.json",
            "FUT-PERF-CONT",
            ["for two hours by noon tomorrow", "for five years by next month", "all morning by 12 p.m. tomorrow", "for ten years by 2030", "for three months by Friday", "for six hours by tonight", "for a year by next quarter", "for four weeks by next Monday", "since 8 a.m. by noon tomorrow", "for two decades by next year"],
            RequiresContinuousSupport: true,
            UsesPastOrParticipleForm: false,
            (_, act) => $"will have been {act.PresentParticiple}",
            (_, _, sig, ans) => $"{sig} → will have been + V-ing ({ans})")
    ];

    public static Dictionary<TenseGenerationSpec, List<ReflexSeedItem>> GenerateAll()
    {
        var result = new Dictionary<TenseGenerationSpec, List<ReflexSeedItem>>();
        var globalKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var globalSignatures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (TenseGenerationSpec spec in Specs)
        {
            List<ReflexSeedItem> items = GenerateForTense(spec, globalKeys, globalSignatures);
            result[spec] = items;
        }

        return result;
    }

    private static List<ReflexSeedItem> GenerateForTense(
        TenseGenerationSpec spec,
        HashSet<string> globalKeys,
        HashSet<string> globalSignatures)
    {
        var candidates = new List<(string Category, string Signal, ulong Hash, ReflexSeedItem Draft)>();

        foreach (SubjectEntry subject in ReflexLexicon.Subjects)
        {
            foreach (VerbAction action in ReflexLexicon.Actions)
            {
                if ((subject.Kinds & action.AllowedSubjects) == 0)
                {
                    continue;
                }

                if (spec.RequiresContinuousSupport && !action.SupportsContinuous)
                {
                    continue;
                }

                foreach (string signal in spec.SignalTags)
                {
                    string template = BuildNaturalTemplate(spec.TenseGroup, subject.Text, action.ObjectPhrase, signal);
                    string answer = spec.Conjugate(subject, action);
                    string ruleVi = spec.BuildRuleVi(subject, action, signal, answer);
                    bool isIrregular = spec.UsesPastOrParticipleForm && action.IsIrregular;

                    string signature = $"{template}|{action.BaseVerb}|{signal}";
                    if (!globalSignatures.Contains(signature))
                    {
                        ulong hash = ComputeFnv1a64($"{spec.TenseGroup}|{action.Category}|{signal}|{template}");
                        var draft = new ReflexSeedItem(
                            template,
                            action.BaseVerb,
                            answer,
                            signal,
                            spec.TenseGroup.ToString(),
                            ruleVi,
                            isIrregular,
                            string.Empty);

                        candidates.Add((action.Category, signal, hash, draft));
                    }
                }
            }
        }

        // Stratified deterministic selection across categories so all 6 domains (DailyLife -> Tech/Business)
        // are well-represented in the 1,000 sentences.
        List<IGrouping<string, (string Category, string Signal, ulong Hash, ReflexSeedItem Draft)>> byCategory = candidates
            .GroupBy(static c => c.Category, StringComparer.Ordinal)
            .OrderBy(static g => g.Key, StringComparer.Ordinal)
            .ToList();

        var selectedDrafts = new List<ReflexSeedItem>(TargetCountPerTense);
        var selectedSignatures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Round-robin pick across categories sorted by deterministic hash
        var queues = byCategory
            .Select(g => new Queue<ReflexSeedItem>(g.OrderBy(static x => x.Hash).Select(static x => x.Draft)))
            .ToList();

        while (selectedDrafts.Count < TargetCountPerTense && queues.Any(static q => q.Count > 0))
        {
            foreach (Queue<ReflexSeedItem> queue in queues)
            {
                if (selectedDrafts.Count >= TargetCountPerTense)
                {
                    break;
                }

                while (queue.Count > 0)
                {
                    ReflexSeedItem candidate = queue.Dequeue();
                    string sig = $"{candidate.SentenceTemplate}|{candidate.BaseVerb}|{candidate.SignalTag}";
                    if (selectedSignatures.Add(sig) && globalSignatures.Add(sig))
                    {
                        selectedDrafts.Add(candidate);
                        break;
                    }
                }
            }
        }

        if (selectedDrafts.Count != TargetCountPerTense)
        {
            throw new InvalidOperationException(
                $"Tense '{spec.TenseGroup}' produced {selectedDrafts.Count} unique items (expected {TargetCountPerTense}).");
        }

        var finalized = new List<ReflexSeedItem>(TargetCountPerTense);
        DateTimeOffset now = new(2026, 12, 4, 0, 0, 0, TimeSpan.Zero);

        for (int i = 0; i < selectedDrafts.Count; i++)
        {
            ReflexSeedItem item = selectedDrafts[i];
            string externalKey = $"REFLEX-{spec.KeyPrefix}-{i + 1:0000}";
            if (!globalKeys.Add(externalKey))
            {
                throw new InvalidOperationException($"Duplicate external key '{externalKey}'.");
            }

            // Validate against actual Domain entity rules
            _ = ReflexQuestion.Create(
                Guid.NewGuid(),
                item.SentenceTemplate,
                item.BaseVerb,
                item.CorrectAnswer,
                item.SignalTag,
                spec.TenseGroup,
                item.RuleVi,
                item.IsIrregular,
                now,
                externalKey);

            finalized.Add(item with { ExternalKey = externalKey });
        }

        return finalized;
    }

    public static void WriteJsonFiles(string outputDir, Dictionary<TenseGenerationSpec, List<ReflexSeedItem>> data)
    {
        Directory.CreateDirectory(outputDir);
        foreach ((TenseGenerationSpec spec, List<ReflexSeedItem> items) in data)
        {
            string path = Path.Combine(outputDir, spec.FileName);
            string json = JsonSerializer.Serialize(items, JsonOptions);
            File.WriteAllText(path, json + Environment.NewLine, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
    }

    private static readonly HashSet<string> PreVerbFrequencyAdverbs = new(StringComparer.OrdinalIgnoreCase)
    {
        "always",
        "usually",
        "often"
    };

    public static string BuildNaturalTemplate(
        ReflexTenseGroup tenseGroup,
        string subjectText,
        string objectPhrase,
        string signal)
    {
        if (tenseGroup == ReflexTenseGroup.PresentSimple && PreVerbFrequencyAdverbs.Contains(signal))
        {
            return $"{subjectText} {signal} {{0}} {objectPhrase}.";
        }

        string ending = signal.EndsWith('.') ? string.Empty : ".";
        return $"{subjectText} {{0}} {objectPhrase} {signal}{ending}";
    }

    private static ulong ComputeFnv1a64(string value)
    {
        const ulong offsetBasis = 14695981039346656037UL;
        const ulong prime = 1099511628211UL;

        ulong hash = offsetBasis;
        foreach (byte b in Encoding.UTF8.GetBytes(value))
        {
            hash ^= b;
            hash *= prime;
        }

        return hash;
    }
}
