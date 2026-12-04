namespace Errify.ReflexSeedGenerator.Lexicon;

[Flags]
public enum SubjectKind
{
    None = 0,
    Personal = 1 << 0,
    Office = 1 << 1,
    Tech = 1 << 2,
    Business = 1 << 3,
    Study = 1 << 4,
    Travel = 1 << 5,
    All = Personal | Office | Tech | Business | Study | Travel
}

public sealed record SubjectEntry(
    string Text,
    bool IsThirdPersonSingular,
    bool IsFirstPersonSingular,
    SubjectKind Kinds);

public sealed record VerbAction(
    string BaseVerb,
    string ThirdPersonS,
    string PastSimple,
    string PastParticiple,
    string PresentParticiple,
    bool IsIrregular,
    string ObjectPhrase,
    SubjectKind AllowedSubjects,
    bool SupportsContinuous = true,
    string Category = "General");

public static class ReflexLexicon
{
    public static IReadOnlyList<SubjectEntry> Subjects { get; } =
    [
        new("I", false, true, SubjectKind.All),
        new("You", false, false, SubjectKind.All),
        new("We", false, false, SubjectKind.All),
        new("They", false, false, SubjectKind.All),
        new("He", true, false, SubjectKind.All),
        new("She", true, false, SubjectKind.All),
        new("Minh", true, false, SubjectKind.All),
        new("Lan", true, false, SubjectKind.All),
        new("My sister", true, false, SubjectKind.Personal | SubjectKind.Study | SubjectKind.Travel),
        new("My brother", true, false, SubjectKind.Personal | SubjectKind.Study | SubjectKind.Travel),
        new("My parents", false, false, SubjectKind.Personal | SubjectKind.Travel),
        new("The manager", true, false, SubjectKind.Office | SubjectKind.Business),
        new("My colleague", true, false, SubjectKind.Office | SubjectKind.Tech | SubjectKind.Business),
        new("Our team", true, false, SubjectKind.Office | SubjectKind.Tech | SubjectKind.Business),
        new("The engineer", true, false, SubjectKind.Tech | SubjectKind.Office),
        new("The developer", true, false, SubjectKind.Tech | SubjectKind.Office),
        new("Our client", true, false, SubjectKind.Business | SubjectKind.Office),
        new("The students", false, false, SubjectKind.Study | SubjectKind.Personal)
    ];

    public static IReadOnlyList<VerbAction> Actions { get; } =
    [
        // --- 1. Daily Life & Home (Đời sống cá nhân & gia đình) ---
        new("cook", "cooks", "cooked", "cooked", "cooking", false, "dinner at home", SubjectKind.Personal, true, "DailyLife"),
        new("cook", "cooks", "cooked", "cooked", "cooking", false, "breakfast in the kitchen", SubjectKind.Personal, true, "DailyLife"),
        new("clean", "cleans", "cleaned", "cleaned", "cleaning", false, "the living room", SubjectKind.Personal, true, "DailyLife"),
        new("wash", "washes", "washed", "washed", "washing", false, "the dishes", SubjectKind.Personal, true, "DailyLife"),
        new("walk", "walks", "walked", "walked", "walking", false, "the dog in the park", SubjectKind.Personal, true, "DailyLife"),
        new("water", "waters", "watered", "watered", "watering", false, "the plants on the balcony", SubjectKind.Personal, true, "DailyLife"),
        new("buy", "buys", "bought", "bought", "buying", true, "fresh groceries", SubjectKind.Personal, true, "DailyLife"),
        new("make", "makes", "made", "made", "making", true, "a cup of coffee", SubjectKind.Personal | SubjectKind.Office, true, "DailyLife"),
        new("drink", "drinks", "drank", "drunk", "drinking", true, "green tea", SubjectKind.Personal | SubjectKind.Office, true, "DailyLife"),
        new("eat", "eats", "ate", "eaten", "eating", true, "a healthy lunch", SubjectKind.Personal | SubjectKind.Study, true, "DailyLife"),
        new("watch", "watches", "watched", "watched", "watching", false, "the evening news", SubjectKind.Personal, true, "DailyLife"),
        new("listen", "listens", "listened", "listened", "listening", false, "to a podcast", SubjectKind.Personal | SubjectKind.Study, true, "DailyLife"),
        new("call", "calls", "called", "called", "calling", false, "relatives back home", SubjectKind.Personal, true, "DailyLife"),
        new("pay", "pays", "paid", "paid", "paying", true, "the electricity bill", SubjectKind.Personal, true, "DailyLife"),
        new("repair", "repairs", "repaired", "repaired", "repairing", false, "the kitchen sink", SubjectKind.Personal, true, "DailyLife"),

        // --- 2. Office & Management (Công việc văn phòng & quản lý) ---
        new("write", "writes", "wrote", "written", "writing", true, "the weekly report", SubjectKind.Office | SubjectKind.Business, true, "Office"),
        new("check", "checks", "checked", "checked", "checking", false, "work emails", SubjectKind.Office | SubjectKind.Tech | SubjectKind.Business, true, "Office"),
        new("attend", "attends", "attended", "attended", "attending", false, "the morning standup", SubjectKind.Office | SubjectKind.Tech, true, "Office"),
        new("prepare", "prepares", "prepared", "prepared", "preparing", false, "the presentation slides", SubjectKind.Office | SubjectKind.Business | SubjectKind.Study, true, "Office"),
        new("review", "reviews", "reviewed", "reviewed", "reviewing", false, "the quarterly budget", SubjectKind.Office | SubjectKind.Business, true, "Office"),
        new("organize", "organizes", "organized", "organized", "organizing", false, "the project folders", SubjectKind.Office | SubjectKind.Tech, true, "Office"),
        new("schedule", "schedules", "scheduled", "scheduled", "scheduling", false, "a team meeting", SubjectKind.Office | SubjectKind.Business, true, "Office"),
        new("send", "sends", "sent", "sent", "sending", true, "the meeting notes", SubjectKind.Office | SubjectKind.Business, true, "Office"),
        new("sign", "signs", "signed", "signed", "signing", false, "the official contract", SubjectKind.Office | SubjectKind.Business, true, "Office"),
        new("print", "prints", "printed", "printed", "printing", false, "the handouts", SubjectKind.Office | SubjectKind.Study, true, "Office"),
        new("update", "updates", "updated", "updated", "updating", false, "the project timeline", SubjectKind.Office | SubjectKind.Tech, true, "Office"),
        new("submit", "submits", "submitted", "submitted", "submitting", false, "the expense claim", SubjectKind.Office, true, "Office"),
        new("lead", "leads", "led", "led", "leading", true, "the planning workshop", SubjectKind.Office | SubjectKind.Business, true, "Office"),
        new("discuss", "discusses", "discussed", "discussed", "discussing", false, "the new policy", SubjectKind.Office | SubjectKind.Business, true, "Office"),

        // --- 3. Tech & Engineering (Công nghệ, kỹ thuật & dự án) ---
        new("fix", "fixes", "fixed", "fixed", "fixing", false, "the login bug", SubjectKind.Tech, true, "Tech"),
        new("test", "tests", "tested", "tested", "testing", false, "the payment API", SubjectKind.Tech, true, "Tech"),
        new("deploy", "deploys", "deployed", "deployed", "deploying", false, "the latest release", SubjectKind.Tech, true, "Tech"),
        new("build", "builds", "built", "built", "building", true, "the analytics dashboard", SubjectKind.Tech, true, "Tech"),
        new("run", "runs", "ran", "run", "running", true, "the automated tests", SubjectKind.Tech, true, "Tech"),
        new("monitor", "monitors", "monitored", "monitored", "monitoring", false, "server performance", SubjectKind.Tech, true, "Tech"),
        new("design", "designs", "designed", "designed", "designing", false, "the mobile interface", SubjectKind.Tech, true, "Tech"),
        new("refactor", "refactors", "refactored", "refactored", "refactoring", false, "the legacy module", SubjectKind.Tech, true, "Tech"),
        new("analyze", "analyzes", "analyzed", "analyzed", "analyzing", false, "the error logs", SubjectKind.Tech | SubjectKind.Business, true, "Tech"),
        new("archive", "archives", "archived", "archived", "archiving", false, "the customer database", SubjectKind.Tech, true, "Tech"),
        new("document", "documents", "documented", "documented", "documenting", false, "the API endpoints", SubjectKind.Tech, true, "Tech"),
        new("debug", "debugs", "debugged", "debugged", "debugging", false, "the memory leak", SubjectKind.Tech, true, "Tech"),

        // --- 4. Business & Clients (Kinh doanh, khách hàng & tài chính) ---
        new("meet", "meets", "met", "met", "meeting", true, "the new client", SubjectKind.Business | SubjectKind.Office, true, "Business"),
        new("negotiate", "negotiates", "negotiated", "negotiated", "negotiating", false, "the service agreement", SubjectKind.Business, true, "Business"),
        new("present", "presents", "presented", "presented", "presenting", false, "the sales proposal", SubjectKind.Business | SubjectKind.Office, true, "Business"),
        new("track", "tracks", "tracked", "tracked", "tracking", false, "monthly revenue", SubjectKind.Business, true, "Business"),
        new("launch", "launches", "launched", "launched", "launching", false, "the marketing campaign", SubjectKind.Business, true, "Business"),
        new("answer", "answers", "answered", "answered", "answering", false, "customer inquiries", SubjectKind.Business | SubjectKind.Office, true, "Business"),
        new("deliver", "delivers", "delivered", "delivered", "delivering", false, "the product demo", SubjectKind.Business | SubjectKind.Tech, true, "Business"),
        new("train", "trains", "trained", "trained", "training", false, "the new interns", SubjectKind.Business | SubjectKind.Office, true, "Business"),
        new("calculate", "calculates", "calculated", "calculated", "calculating", false, "the annual profit", SubjectKind.Business, true, "Business"),
        new("approve", "approves", "approved", "approved", "approving", false, "the vendor invoice", SubjectKind.Business | SubjectKind.Office, true, "Business"),

        // --- 5. Study & Health (Học tập, kỹ năng & sức khỏe) ---
        new("study", "studies", "studied", "studied", "studying", false, "English grammar", SubjectKind.Study | SubjectKind.Personal, true, "StudyHealth"),
        new("practice", "practices", "practiced", "practiced", "practicing", false, "speaking skills", SubjectKind.Study | SubjectKind.Personal, true, "StudyHealth"),
        new("read", "reads", "read", "read", "reading", true, "a technical book", SubjectKind.Study | SubjectKind.Tech | SubjectKind.Personal, true, "StudyHealth"),
        new("take", "takes", "took", "taken", "taking", true, "notes during the lecture", SubjectKind.Study, true, "StudyHealth"),
        new("solve", "solves", "solved", "solved", "solving", false, "the math exercises", SubjectKind.Study, true, "StudyHealth"),
        new("jog", "jogs", "jogged", "jogged", "jogging", false, "around the lake", SubjectKind.Personal | SubjectKind.Study, true, "StudyHealth"),
        new("stretch", "stretches", "stretched", "stretched", "stretching", false, "for ten minutes", SubjectKind.Personal | SubjectKind.Study, true, "StudyHealth"),
        new("sleep", "sleeps", "slept", "slept", "sleeping", true, "for eight hours", SubjectKind.Personal | SubjectKind.Study, true, "StudyHealth"),

        // --- 6. Travel & Social (Du lịch, di chuyển & giao tiếp) ---
        new("drive", "drives", "drove", "driven", "driving", true, "to the office", SubjectKind.Personal | SubjectKind.Office | SubjectKind.Travel, true, "TravelSocial"),
        new("catch", "catches", "caught", "caught", "catching", true, "the early train", SubjectKind.Personal | SubjectKind.Travel, true, "TravelSocial"),
        new("book", "books", "booked", "booked", "booking", false, "the flight tickets", SubjectKind.Travel | SubjectKind.Business, true, "TravelSocial"),
        new("pack", "packs", "packed", "packed", "packing", false, "the travel suitcase", SubjectKind.Travel | SubjectKind.Personal, true, "TravelSocial"),
        new("visit", "visits", "visited", "visited", "visiting", false, "old friends in Da Nang", SubjectKind.Travel | SubjectKind.Personal, true, "TravelSocial"),
        new("take", "takes", "took", "taken", "taking", true, "photos of the sunset", SubjectKind.Travel | SubjectKind.Personal, true, "TravelSocial"),
        new("speak", "speaks", "spoke", "spoken", "speaking", true, "with international guests", SubjectKind.Travel | SubjectKind.Business, true, "TravelSocial"),
        new("give", "gives", "gave", "given", "giving", true, "a short welcome speech", SubjectKind.Business | SubjectKind.Office | SubjectKind.Travel, true, "TravelSocial")
    ];
}
