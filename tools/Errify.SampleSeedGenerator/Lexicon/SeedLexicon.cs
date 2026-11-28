using Errify.QuestionBank.Domain.Enums;

namespace Errify.SampleSeedGenerator.Lexicon;

public sealed record SubjectEntry(string Text, bool IsPlural, bool IsHuman);

public static class SharedSubjects
{
    // 10 singular human subjects per CEFR level (disjoint across levels for rich variety)
    public static IReadOnlyList<string> SingularHuman(ContentLevel level) => level switch
    {
        ContentLevel.A1 =>
        [
            "Lan", "Minh", "My sister", "My brother", "Our teacher",
            "David", "Anna", "Her mother", "His father", "Tom"
        ],
        ContentLevel.A2 =>
        [
            "Hoa", "Nam", "My cousin", "The nurse", "Our neighbor",
            "Sarah", "Peter", "My uncle", "The driver", "Mai"
        ],
        ContentLevel.B1 =>
        [
            "The project manager", "Our sales director", "Ms. Trang", "The senior engineer", "Mr. Quang",
            "The new intern", "The team leader", "Dr. Linh", "The regional coordinator", "The customer advisor"
        ],
        ContentLevel.B2 =>
        [
            "The chief analyst", "The operations director", "Professor Hanh", "The lead architect", "The financial controller",
            "The research fellow", "The quality auditor", "The product strategist", "The legal counsel", "The program coordinator"
        ],
        ContentLevel.C1 =>
        [
            "The principal investigator", "The regulatory commissioner", "The chief economist", "The senior diplomat", "The policy director",
            "The managing partner", "The clinical specialist", "The editorial board chair", "The chief sustainability officer", "The lead statistician"
        ],
        ContentLevel.C2 =>
        [
            "The constitutional scholar", "The central bank governor", "The appellate judge", "The chief epidemiologist", "The sovereign debt negotiator",
            "The principal ethicist", "The antitrust commissioner", "The macroprudential advisor", "The chief actuary", "The lead paleoclimatologist"
        ],
        _ => throw new ArgumentOutOfRangeException(nameof(level))
    };

    public static IReadOnlyList<string> PluralHuman(ContentLevel level) => level switch
    {
        ContentLevel.A1 =>
        [
            "Lan and Minh", "My parents", "The students", "My friends", "They",
            "The children", "We", "Our teachers", "Anna and Tom", "My brothers"
        ],
        ContentLevel.A2 =>
        [
            "The volunteers", "Our classmates", "My cousins", "The tourists", "The workers",
            "Hoa and Nam", "The doctors", "The players", "My neighbors", "The chefs"
        ],
        ContentLevel.B1 =>
        [
            "The engineers", "Our marketing specialists", "The local residents", "The interns", "The branch managers",
            "The university lecturers", "The journalists", "The designers", "The coordinators", "The consultants"
        ],
        ContentLevel.B2 =>
        [
            "The senior analysts", "The compliance officers", "The research fellows", "The regional directors", "The software architects",
            "The audit committee members", "The urban planners", "The logistics specialists", "The clinical researchers", "The policy advisors"
        ],
        ContentLevel.C1 =>
        [
            "The principal investigators", "The appellate attorneys", "The macroeconomic forecasters", "The climate scientists", "The parliamentary delegates",
            "The institutional investors", "The diplomatic envoys", "The bioethics panelists", "The antitrust regulators", "The editorial reviewers"
        ],
        ContentLevel.C2 =>
        [
            "The constitutional jurists", "The central bankers", "The sovereign bond analysts", "The epidemiological modelers", "The international arbitrators",
            "The monetary theorists", "The chief actuaries", "The geopolitical strategists", "The forensic accountants", "The comparative linguists"
        ],
        _ => throw new ArgumentOutOfRangeException(nameof(level))
    };

    public static IReadOnlyList<string> Cities(ContentLevel level) => level switch
    {
        ContentLevel.A1 => ["Hanoi", "Hue", "Da Nang", "Can Tho", "Nha Trang", "Da Lat", "Hai Phong", "Vung Tau", "Quy Nhon", "Hoi An"],
        ContentLevel.A2 => ["Ho Chi Minh City", "Singapore", "Bangkok", "Tokyo", "Seoul", "Sydney", "London", "Paris", "Osaka", "Melbourne"],
        ContentLevel.B1 => ["Amsterdam", "Zurich", "Toronto", "Dublin", "Vienna", "Munich", "Stockholm", "Prague", "Lisbon", "Auckland"],
        ContentLevel.B2 => ["Frankfurt", "Brussels", "Copenhagen", "Helsinki", "Geneva", "Edinburgh", "Montreal", "Vancouver", "Rotterdam", "Milan"],
        ContentLevel.C1 => ["Luxembourg", "Basel", "Strasbourg", "The Hague", "Oslo", "Reykjavik", "Lausanne", "Heidelberg", "Ghent", "Utrecht"],
        ContentLevel.C2 => ["Cambridge", "Oxford", "Bologna", "Leiden", "Uppsala", "Göttingen", "Freiburg", "St. Gallen", "Leuven", "Turin"],
        _ => throw new ArgumentOutOfRangeException(nameof(level))
    };
}
