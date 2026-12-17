namespace Errify.QuestionBank.Domain.Services;

/// <summary>
/// Conjugates English base verbs to Past Simple (V2) to support valid alternative answers
/// in Reflex questions (e.g. accepting Past Simple "read" alongside Past Perfect "had read"
/// in sentences with "before ...").
/// </summary>
public static class ReflexVerbConjugator
{
    private static readonly Dictionary<string, string> IrregularPastSimple = new(StringComparer.OrdinalIgnoreCase)
    {
        ["be"] = "was",
        ["become"] = "became",
        ["begin"] = "began",
        ["bite"] = "bit",
        ["break"] = "broke",
        ["bring"] = "brought",
        ["build"] = "built",
        ["buy"] = "bought",
        ["catch"] = "caught",
        ["choose"] = "chose",
        ["come"] = "came",
        ["cost"] = "cost",
        ["cut"] = "cut",
        ["dig"] = "dug",
        ["do"] = "did",
        ["draw"] = "drew",
        ["drink"] = "drank",
        ["drive"] = "drove",
        ["eat"] = "ate",
        ["fall"] = "fell",
        ["feed"] = "fed",
        ["feel"] = "felt",
        ["fight"] = "fought",
        ["find"] = "found",
        ["fly"] = "flew",
        ["forget"] = "forgot",
        ["forgive"] = "forgave",
        ["freeze"] = "froze",
        ["get"] = "got",
        ["give"] = "gave",
        ["go"] = "went",
        ["grow"] = "grew",
        ["hang"] = "hung",
        ["have"] = "had",
        ["hear"] = "heard",
        ["hide"] = "hid",
        ["hit"] = "hit",
        ["hold"] = "held",
        ["hurt"] = "hurt",
        ["keep"] = "kept",
        ["know"] = "knew",
        ["lead"] = "led",
        ["leave"] = "left",
        ["lend"] = "lent",
        ["let"] = "let",
        ["lie"] = "lay",
        ["light"] = "lit",
        ["lose"] = "lost",
        ["make"] = "made",
        ["mean"] = "meant",
        ["meet"] = "met",
        ["pay"] = "paid",
        ["put"] = "put",
        ["read"] = "read",
        ["ride"] = "rode",
        ["ring"] = "rang",
        ["rise"] = "rose",
        ["run"] = "ran",
        ["say"] = "said",
        ["see"] = "saw",
        ["sell"] = "sold",
        ["send"] = "sent",
        ["set"] = "set",
        ["shake"] = "shook",
        ["shine"] = "shone",
        ["shoot"] = "shot",
        ["show"] = "showed",
        ["shut"] = "shut",
        ["sing"] = "sang",
        ["sink"] = "sank",
        ["sit"] = "sat",
        ["sleep"] = "slept",
        ["slide"] = "slid",
        ["speak"] = "spoke",
        ["spend"] = "spent",
        ["spread"] = "spread",
        ["stand"] = "stood",
        ["steal"] = "stole",
        ["stick"] = "stuck",
        ["strike"] = "struck",
        ["swear"] = "swore",
        ["sweep"] = "swept",
        ["swim"] = "swam",
        ["swing"] = "swung",
        ["take"] = "took",
        ["teach"] = "taught",
        ["tear"] = "tore",
        ["tell"] = "told",
        ["think"] = "thought",
        ["throw"] = "threw",
        ["understand"] = "understood",
        ["wake"] = "woke",
        ["wear"] = "wore",
        ["win"] = "won",
        ["write"] = "wrote"
    };

    private static readonly HashSet<string> DoubleConsonantVerbs = new(StringComparer.OrdinalIgnoreCase)
    {
        "stop", "plan", "drop", "shop", "chat", "clap", "grab", "hop", "jog", "nod",
        "pat", "rob", "rub", "skip", "slip", "snap", "step", "tap", "tip", "trip",
        "wrap", "zip", "prefer", "refer", "occur", "admit", "commit", "permit", "regret",
        "submit", "control", "travel", "cancel"
    };

    public static string ToPastSimple(string baseVerb)
    {
        string verb = (baseVerb ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(verb))
        {
            return string.Empty;
        }

        // Handle phrasal verbs like "wake up" -> "woke up"
        int spaceIdx = verb.IndexOf(' ');
        if (spaceIdx > 0)
        {
            string head = verb[..spaceIdx];
            string tail = verb[spaceIdx..];
            return ToPastSimple(head) + tail;
        }

        if (IrregularPastSimple.TryGetValue(verb, out string? irregular))
        {
            return irregular;
        }

        if (DoubleConsonantVerbs.Contains(verb))
        {
            return verb + verb[^1] + "ed";
        }

        if (verb.EndsWith('e'))
        {
            return verb + "d";
        }

        if (verb.Length >= 2 && verb.EndsWith('y') && !IsVowel(verb[^2]))
        {
            return verb[..^1] + "ied";
        }

        return verb + "ed";
    }

    private static bool IsVowel(char c) => c is 'a' or 'e' or 'i' or 'o' or 'u';
}
