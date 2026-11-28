using Errify.QuestionBank.Domain.Enums;
using Errify.SampleSeedGenerator.Core;
using Errify.SampleSeedGenerator.Lexicon;

namespace Errify.SampleSeedGenerator.Recipes;

public static class PrepositionsRecipes
{
    public static IReadOnlyList<IPatternRecipe> All() =>
    [
        new ForSinceConfusionRecipe(),
        new PrepositionTimeRecipe(),
        new PrepositionPlaceRecipe(),
        new PrepositionOmissionOrRedundantRecipe()
    ];

    // 14. FOR_SINCE_CONFUSION
    private sealed class ForSinceConfusionRecipe : IPatternRecipe
    {
        public string PatternCode => "FOR_SINCE_CONFUSION";

        private sealed record Item(string Clause, string Correct, string TimeRest, string ReasonVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("has lived in Hue", "since", "2020.", "'2020' là mốc thời gian bắt đầu nên dùng 'since'"),
                    new("has studied English", "for", "three years.", "'three years' là khoảng thời gian nên dùng 'for'"),
                    new("has worked at this shop", "since", "last Monday.", "'last Monday' là mốc thời gian cụ thể nên dùng 'since'"),
                    new("has waited at the station", "for", "twenty minutes.", "'twenty minutes' là khoảng thời gian nên dùng 'for'"),
                    new("has known our teacher", "since", "September.", "'September' là mốc bắt đầu nên dùng 'since'")
                ],
                ContentLevel.A2 =>
                [
                    new("has played badminton", "for", "almost five years.", "'almost five years' là khoảng thời gian nên dùng 'for'"),
                    new("has lived near the river", "since", "childhood.", "'childhood' là mốc bắt đầu trong quá khứ nên dùng 'since'"),
                    new("has kept that old diary", "for", "more than a decade.", "'more than a decade' là khoảng thời gian nên dùng 'for'"),
                    new("has been awake", "since", "five o'clock this morning.", "'five o'clock this morning' là mốc thời điểm cụ thể nên dùng 'since'"),
                    new("has stayed in Da Nang", "for", "two whole weeks.", "'two whole weeks' là khoảng thời gian nên dùng 'for'")
                ],
                ContentLevel.B1 =>
                [
                    new("has managed the northern branch", "since", "the company restructured in 2021.", "mệnh đề 'the company restructured in 2021' là mốc bắt đầu nên dùng 'since'"),
                    new("has collaborated with overseas suppliers", "for", "over six consecutive years.", "'over six consecutive years' là khoảng thời gian nên dùng 'for'"),
                    new("has led the customer support unit", "since", "graduating from university.", "'graduating from university' là mốc thời gian bắt đầu nên dùng 'since'"),
                    new("has tracked quarterly expenses", "for", "nearly eighteen months.", "'nearly eighteen months' là khoảng thời gian nên dùng 'for'"),
                    new("has volunteered at the clinic", "since", "moving to the neighborhood.", "'moving to the neighborhood' là mốc bắt đầu nên dùng 'since'")
                ],
                ContentLevel.B2 =>
                [
                    new("has overseen regional compliance audits", "since", "the revised statute took effect.", "'the revised statute took effect' là mốc thời gian nên dùng 'since'"),
                    new("has refined the forecasting pipeline", "for", "the past four quarters.", "'the past four quarters' là khoảng thời gian nên dùng 'for'"),
                    new("has advised municipal planners", "since", "returning from Geneva in 2019.", "'returning from Geneva in 2019' là mốc bắt đầu nên dùng 'since'"),
                    new("has maintained an unbroken safety record", "for", "seven consecutive fiscal years.", "'seven consecutive fiscal years' là khoảng thời gian nên dùng 'for'"),
                    new("has advocated open data standards", "since", "joining the executive board.", "'joining the executive board' là mốc bắt đầu nên dùng 'since'")
                ],
                ContentLevel.C1 =>
                [
                    new("has scrutinized sovereign debt sustainability", "since", "the 2018 liquidity shock.", "'the 2018 liquidity shock' là mốc sự kiện cụ thể nên dùng 'since'"),
                    new("has deliberated over the regulatory draft", "for", "the better part of a decade.", "'the better part of a decade' là khoảng thời gian nên dùng 'for'"),
                    new("has chaired the bioethics commission", "since", "parliament ratified the charter.", "'parliament ratified the charter' là mốc bắt đầu nên dùng 'since'"),
                    new("has curated longitudinal climate datasets", "for", "upwards of fifteen years.", "'upwards of fifteen years' là khoảng thời gian nên dùng 'for'"),
                    new("has served on the editorial council", "since", "the journal's inaugural issue.", "'the journal's inaugural issue' là mốc bắt đầu nên dùng 'since'")
                ],
                ContentLevel.C2 =>
                [
                    new("has interrogated procyclical capital rules", "since", "the Basel III framework emerged.", "'the Basel III framework emerged' là mốc sự kiện nên dùng 'since'"),
                    new("has pursued comparative constitutional research", "for", "well over two decades.", "'well over two decades' là khoảng thời gian nên dùng 'for'"),
                    new("has championed judicial independence", "since", "assuming office in 2016.", "'assuming office in 2016' là mốc bắt đầu nên dùng 'since'"),
                    new("has monitored cross-border capital flows", "for", "an uninterrupted span of twelve years.", "'an uninterrupted span of twelve years' là khoảng thời gian nên dùng 'for'"),
                    new("has mediated bilateral arbitration disputes", "since", "the treaty entered into force.", "'the treaty entered into force' là mốc bắt đầu nên dùng 'since'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"FSNC-{level}", subjects, items, (subj, item, idx) =>
            {
                string opposite = item.Correct == "for" ? "since" : "for";
                return new GeneratedSeedDraft(
                    $"FSNC-{level}-{idx:00}",
                    $"{subj} {item.Clause} ___ {item.TimeRest}",
                    $"Trong thì hiện tại hoàn thành, {item.ReasonVi}, không dùng nhầm sang '{opposite}'.",
                    item.Correct,
                    [opposite, "from", "during"]);
            });
        }
    }

    // 15. PREPOSITION_TIME_IN_ON_AT
    private sealed class PrepositionTimeRecipe : IPatternRecipe
    {
        public string PatternCode => "PREPOSITION_TIME_IN_ON_AT";

        private sealed record Item(string Clause, string Correct, string TimeRest, string ReasonVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("usually wakes up", "at", "six o'clock every weekday.", "Trước giờ giấc cụ thể ('six o'clock') dùng giới từ 'at'"),
                    new("has an English test", "on", "Monday morning.", "Trước thứ trong tuần ('Monday morning') dùng giới từ 'on'"),
                    new("was born", "in", "August.", "Trước tháng ('August') không kèm ngày dùng giới từ 'in'"),
                    new("always drinks warm milk", "at", "night before sleeping.", "Cụm cố định chỉ ban đêm dùng 'at night'"),
                    new("visits relatives in Hue", "in", "the summer.", "Trước mùa trong năm ('the summer') dùng giới từ 'in'")
                ],
                ContentLevel.A2 =>
                [
                    new("booked the flight", "on", "May 14th for the family trip.", "Trước ngày tháng cụ thể ('May 14th') dùng giới từ 'on'"),
                    new("arrived at the station", "at", "noon to meet the guests.", "Trước mốc 'noon' dùng giới từ 'at'"),
                    new("started learning piano", "in", "2019 at a community center.", "Trước năm ('2019') dùng giới từ 'in'"),
                    new("often goes jogging", "in", "the early morning.", "Trước buổi trong ngày ('the early morning') dùng giới từ 'in'"),
                    new("celebrates with friends", "on", "New Year's Eve.", "Trước ngày lễ cụ thể có 'Day/Eve' dùng giới từ 'on'")
                ],
                ContentLevel.B1 =>
                [
                    new("scheduled the product demonstration", "at", "2:30 p.m. sharp.", "Trước giờ cụ thể ('2:30 p.m.') dùng giới từ 'at'"),
                    new("submitted the quarterly audit", "on", "the first Friday of the month.", "Trước ngày/thứ xác định dùng giới từ 'on'"),
                    new("completed the engineering fellowship", "in", "the autumn of 2022.", "Trước mùa/năm ('the autumn of 2022') dùng giới từ 'in'"),
                    new("signed the partnership agreement", "on", "October 3rd after final review.", "Trước ngày tháng cụ thể ('October 3rd') dùng giới từ 'on'"),
                    new("prefers drafting complex reports", "in", "the afternoon when the office is quiet.", "Trước buổi trong ngày ('the afternoon') dùng giới từ 'in'")
                ],
                ContentLevel.B2 =>
                [
                    new("announced the policy overhaul", "on", "the opening day of the summit.", "Trước cụm chỉ một ngày cụ thể ('the opening day') dùng giới từ 'on'"),
                    new("released the earnings briefing", "at", "midnight Tokyo time.", "Trước mốc thời điểm 'midnight' dùng giới từ 'at'"),
                    new("launched the regional expansion", "in", "the third quarter of 2023.", "Trước khoảng thời gian như quý/năm dùng giới từ 'in'"),
                    new("delivered the keynote lecture", "on", "Wednesday afternoon without notes.", "Trước thứ kèm buổi ('Wednesday afternoon') dùng giới từ 'on'"),
                    new("joined the advisory board", "in", "the early 2010s.", "Trước thập kỷ ('the early 2010s') dùng giới từ 'in'")
                ],
                ContentLevel.C1 =>
                [
                    new("tabled the constitutional amendment", "on", "the final sitting day of parliament.", "Trước một ngày xác định ('the final sitting day') dùng giới từ 'on'"),
                    new("concluded the multilateral talks", "at", "dawn after twelve hours of debate.", "Trước thời điểm trong ngày như 'dawn' dùng giới từ 'at'"),
                    new("published the foundational study", "in", "the late twentieth century.", "Trước thế kỷ ('the late twentieth century') dùng giới từ 'in'"),
                    new("convened the emergency panel", "on", "the eve of the central bank's vote.", "Trước cụm 'the eve of...' chỉ một ngày cụ thể dùng 'on'"),
                    new("entered diplomatic service", "in", "November 2014 following accreditation.", "Trước tháng và năm không có ngày cụ thể dùng giới từ 'in'")
                ],
                ContentLevel.C2 =>
                [
                    new("promulgated the emergency liquidity directive", "at", "the stroke of midnight.", "Trước mốc thời điểm chính xác ('the stroke of midnight') dùng 'at'"),
                    new("ratified the sovereign restructuring accord", "on", "the anniversary of the original treaty.", "Trước ngày kỷ niệm cụ thể dùng giới từ 'on'"),
                    new("documented comparable monetary regimes", "in", "the interwar period.", "Trước giai đoạn lịch sử ('the interwar period') dùng giới từ 'in'"),
                    new("filed the dissenting opinion", "on", "the morning of the appellate verdict.", "Trước buổi của một ngày cụ thể ('the morning of...') dùng 'on'"),
                    new("recalibrated the inflation target", "at", "the outset of the fiscal cycle.", "Cụm thời điểm cố định 'at the outset of' dùng giới từ 'at'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"PRTM-{level}", subjects, items, (subj, item, idx) =>
            {
                string[] others = new[] { "in", "on", "at", "by" }.Where(x => x != item.Correct).ToArray();
                return new GeneratedSeedDraft(
                    $"PRTM-{level}-{idx:00}",
                    $"{subj} {item.Clause} ___ {item.TimeRest}",
                    $"{item.ReasonVi}; vì vậy đáp án đúng là '{item.Correct}'.",
                    item.Correct,
                    others);
            });
        }
    }

    // 16. PREPOSITION_PLACE_IN_ON_AT
    private sealed class PrepositionPlaceRecipe : IPatternRecipe
    {
        public string PatternCode => "PREPOSITION_PLACE_IN_ON_AT";

        private sealed record Item(string Clause, string Correct, string PlaceRest, string ReasonVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("lives", "in", "a small house near the lake.", "Không gian khép kín ('a small house') dùng giới từ 'in'"),
                    new("put the notebook", "on", "the wooden desk.", "Vị trí trên bề mặt ('the wooden desk') dùng giới từ 'on'"),
                    new("is waiting", "at", "the main bus stop right now.", "Điểm địa lý cụ thể ('the main bus stop') dùng giới từ 'at'"),
                    new("hung a bright calendar", "on", "the classroom wall.", "Bề mặt phẳng ('the classroom wall') dùng giới từ 'on'"),
                    new("works", "in", "Hanoi during the school year.", "Thành phố/quốc gia ('Hanoi') dùng giới từ 'in'")
                ],
                ContentLevel.A2 =>
                [
                    new("left the spare key", "on", "the top shelf of the cupboard.", "Vị trí nằm trên bề mặt kệ ('the top shelf') dùng giới từ 'on'"),
                    new("met the tour group", "at", "the entrance of the museum.", "Điểm hẹn cụ thể ('the entrance') dùng giới từ 'at'"),
                    new("found an old receipt", "in", "the front pocket of the coat.", "Bên trong không gian kín ('the front pocket') dùng giới từ 'in'"),
                    new("noticed a helpful map", "on", "the back page of the guidebook.", "Trên mặt trang giấy ('the back page') dùng giới từ 'on'"),
                    new("stopped briefly", "at", "the traffic light before turning left.", "Một điểm giao thông xác định ('the traffic light') dùng giới từ 'at'")
                ],
                ContentLevel.B1 =>
                [
                    new("reserved a conference suite", "on", "the fifth floor of the tower.", "Trước tầng lầu ('the fifth floor') dùng giới từ 'on'"),
                    new("greeted the visiting delegates", "at", "the international terminal.", "Điểm công trình/ga cụ thể ('the international terminal') dùng 'at'"),
                    new("stored the backup drives", "in", "a climate-controlled cabinet.", "Bên trong không gian chứa ('a climate-controlled cabinet') dùng 'in'"),
                    new("spotted a subtle typo", "on", "the cover of the annual brochure.", "Trên bề mặt bìa ('the cover') dùng giới từ 'on'"),
                    new("opened a regional hub", "in", "central Vietnam last spring.", "Khu vực địa lý rộng ('central Vietnam') dùng giới từ 'in'")
                ],
                ContentLevel.B2 =>
                [
                    new("presented the prototype", "at", "the Zurich technology symposium.", "Sự kiện/địa điểm tổ chức cụ thể dùng giới từ 'at'"),
                    new("installed solar arrays", "on", "the flat roof of the warehouse.", "Trên bề mặt mái nhà ('the flat roof') dùng giới từ 'on'"),
                    new("archived the raw audit logs", "in", "an encrypted regional repository.", "Bên trong kho lưu trữ ('repository') dùng giới từ 'in'"),
                    new("signed the memorandum", "at", "the headquarters in Brussels.", "Tại một điểm trụ sở xác định ('the headquarters') dùng 'at'"),
                    new("highlighted key metrics", "on", "the left-hand side of the chart.", "Vị trí bề mặt ('the left-hand side') dùng giới từ 'on'")
                ],
                ContentLevel.C1 =>
                [
                    new("testified before the committee", "in", "the upper chamber of parliament.", "Bên trong hội trường/phòng họp kín ('the upper chamber') dùng 'in'"),
                    new("identified a crucial footnote", "at", "the bottom of page forty-two.", "Điểm vị trí 'at the bottom of' dùng giới từ 'at'"),
                    new("mapped coastal erosion zones", "on", "the eastern seaboard of the peninsula.", "Trên dải bề mặt bờ biển ('the eastern seaboard') dùng 'on'"),
                    new("negotiated tariff schedules", "at", "the Geneva diplomatic mission.", "Tại cơ quan/địa điểm cụ thể ('the mission') dùng 'at'"),
                    new("preserved rare legal codices", "in", "the national archival vault.", "Bên trong kho lưu trữ kín ('vault') dùng giới từ 'in'")
                ],
                ContentLevel.C2 =>
                [
                    new("examined structural fissures", "in", "the sovereign bond markets of southern Europe.", "Bên trong phạm vi thị trường/khu vực dùng giới từ 'in'"),
                    new("delivered the inaugural address", "at", "the International Court of Justice in The Hague.", "Tại địa điểm cơ quan xác định dùng giới từ 'at'"),
                    new("inscribed marginal annotations", "on", "the reverse side of the manuscript.", "Trên bề mặt mặt sau ('the reverse side') dùng giới từ 'on'"),
                    new("pinpointed an anomaly", "at", "the intersection of fiscal and monetary policy.", "Điểm giao cắt ('at the intersection of') dùng giới từ 'at'"),
                    new("recorded divergent precedents", "in", "three separate federal jurisdictions.", "Trong phạm vi địa hạt pháp lý ('jurisdictions') dùng giới từ 'in'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"PRPL-{level}", subjects, items, (subj, item, idx) =>
            {
                string[] others = new[] { "in", "on", "at", "to" }.Where(x => x != item.Correct).ToArray();
                return new GeneratedSeedDraft(
                    $"PRPL-{level}-{idx:00}",
                    $"{subj} {item.Clause} ___ {item.PlaceRest}",
                    $"{item.ReasonVi}; vì vậy cần chọn '{item.Correct}'.",
                    item.Correct,
                    others);
            });
        }
    }

    // 17. PREPOSITION_OMISSION_OR_REDUNDANT
    private sealed class PrepositionOmissionOrRedundantRecipe : IPatternRecipe
    {
        public string PatternCode => "PREPOSITION_OMISSION_OR_REDUNDANT";

        private sealed record Item(string Correct, string Rest, string[] Distractors, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("listens to", "English songs every evening.", ["listens", "listens at"], "Động từ 'listen' bắt buộc có giới từ 'to' trước tân ngữ"),
                    new("discussed", "the homework plan with classmates.", ["discussed about", "discussed on"], "'discuss' là ngoại động từ trực tiếp, không thêm giới từ 'about'"),
                    new("entered", "the classroom quietly at eight o'clock.", ["entered into", "entered to"], "'enter' (đi vào phòng) đi thẳng với tân ngữ, không dùng 'into'"),
                    new("waited for", "the morning bus in the rain.", ["waited", "waited to"], "Cụm động từ 'wait for' bắt buộc có giới từ 'for' trước đối tượng"),
                    new("answered", "the teacher's question clearly.", ["answered to", "answered for"], "'answer' đi trực tiếp với tân ngữ, không thêm 'to'")
                ],
                ContentLevel.A2 =>
                [
                    new("married", "a kind doctor from Da Nang in 2022.", ["married with", "married to"], "Ở dạng chủ động, 'marry' đi trực tiếp với tân ngữ, không dùng 'with'"),
                    new("depends on", "public buses to reach the office.", ["depends", "depends of"], "Động từ 'depend' luôn đi kèm giới từ 'on'"),
                    new("contacted", "the hotel reception about the lost bag.", ["contacted with", "contacted to"], "'contact' là ngoại động từ trực tiếp, không thêm 'with' hay 'to'"),
                    new("apologized for", "arriving ten minutes late.", ["apologized", "apologized about"], "Xin lỗi về điều gì dùng 'apologize for'"),
                    new("reached", "the airport half an hour before boarding.", ["reached to", "reached at"], "'reach' đi thẳng với địa điểm, không thêm 'to' hay 'at'")
                ],
                ContentLevel.B1 =>
                [
                    new("emphasized", "the importance of regular safety drills.", ["emphasized on", "emphasized about", "emphasized to"], "'emphasize' đi trực tiếp với tân ngữ, không thêm giới từ 'on' hay 'about'"),
                    new("insisted on", "checking every invoice before payment.", ["insisted", "insisted about", "insisted to"], "Động từ 'insist' bắt buộc đi kèm giới từ 'on'"),
                    new("mentioned", "the upcoming deadline during the call.", ["mentioned about", "mentioned on", "mentioned to"], "'mention' đi trực tiếp với nội dung được nhắc, không thêm 'about'"),
                    new("consists of", "five well-structured training modules.", ["consists", "consists with", "consists in"], "Cấu trúc 'consist of' bắt buộc có giới từ 'of'"),
                    new("approached", "the regional director with a clear proposal.", ["approached to", "approached at", "approached with"], "'approach' (tiếp cận ai) đi trực tiếp với tân ngữ, không thêm 'to'")
                ],
                ContentLevel.B2 =>
                [
                    new("comprises", "four specialized research units.", ["comprises of", "comprises with", "comprises in"], "'comprise' ở dạng chủ động không đi kèm giới từ 'of'"),
                    new("complies with", "international data-protection standards.", ["complies", "complies to", "complies on"], "Tuân thủ quy định bắt buộc dùng 'comply with'"),
                    new("addressed", "the supply bottleneck in yesterday's memo.", ["addressed about", "addressed on", "addressed to"], "'address' (giải quyết vấn đề) là ngoại động từ trực tiếp, không thêm 'about'"),
                    new("contributed to", "a twenty-percent drop in energy waste.", ["contributed", "contributed for", "contributed on"], "Đóng góp vào kết quả dùng 'contribute to'"),
                    new("requested", "an independent review of the procurement logs.", ["requested for", "requested about", "requested to"], "Động từ 'request' không thêm thừa giới từ 'for'")
                ],
                ContentLevel.C1 =>
                [
                    new("advocated", "stricter disclosure rules for institutional funds.", ["advocated for", "advocated about", "advocated on"], "Ở văn phong trang trọng chuẩn, 'advocate' là ngoại động từ trực tiếp không cần 'about/on' (chọn 'advocated')"),
                    new("abstained from", "voting on the contested tariff clause.", ["abstained", "abstained of", "abstained to"], "Động từ 'abstain' bắt buộc đi với giới từ 'from'"),
                    new("resembles", "the regulatory architecture adopted in Singapore.", ["resembles to", "resembles with", "resembles like"], "'resemble' đi thẳng với tân ngữ, không thêm 'to' hay 'with'"),
                    new("adheres to", "rigorous peer-review protocols.", ["adheres", "adheres with", "adheres on"], "Tuân thủ chặt chẽ dùng 'adhere to'"),
                    new("scrutinized", "the fiscal assumptions behind the forecast.", ["scrutinized on", "scrutinized about", "scrutinized at"], "'scrutinize' là ngoại động từ trực tiếp, không thêm giới từ")
                ],
                ContentLevel.C2 =>
                [
                    new("lacks", "sufficient statutory authority to intervene.", ["lacks of", "lacks in", "lacks with"], "Động từ 'lack' đi trực tiếp với tân ngữ, không thêm 'of'"),
                    new("concurs with", "the dissenting assessment of systemic risk.", ["concurs", "concurs to", "concurs on"], "Đồng tình với quan điểm của ai dùng 'concur with'"),
                    new("circumvented", "the legacy cap through bilateral swaps.", ["circumvented around", "circumvented over", "circumvented to"], "'circumvent' đi thẳng với tân ngữ, không thêm thừa 'around'"),
                    new("presides over", "the appellate arbitration tribunal.", ["presides", "presides on", "presides at"], "Chủ tọa một hội đồng dùng cụm bắt buộc 'preside over'"),
                    new("elucidated", "the doctrinal ambiguity in a concise footnote.", ["elucidated about", "elucidated on", "elucidated to"], "'elucidate' là ngoại động từ trực tiếp, không thêm 'about/on'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            // For B1 item 4 ("consists of"), replace with human-compatible verb "participated in"
            if (level == ContentLevel.B1)
            {
                items[3] = new("participated in", "five well-structured training workshops.", ["participated", "participated on", "participated to"], "Tham gia vào hoạt động bắt buộc dùng 'participate in'");
            }

            if (level == ContentLevel.B2)
            {
                items[0] = new("investigated", "four specialized procurement cases last quarter.", ["investigated into", "investigated about", "investigated on"], "Động từ 'investigate' đi trực tiếp với tân ngữ, không thêm thừa 'into'");
                items[1] = new("complied with", "international data-protection standards.", ["complied", "complied to", "complied on"], "Tuân thủ quy định bắt buộc dùng 'comply with'");
            }

            if (level == ContentLevel.C1)
            {
                items[0] = new("regretted", "the delayed disclosure of the clinical dataset.", ["regretted about", "regretted for", "regretted on"], "'regret' đi trực tiếp với tân ngữ, không thêm 'about' hay 'for'");
                items[2] = new("opposed", "the regulatory architecture proposed in the draft.", ["opposed to", "opposed against", "opposed with"], "Động từ 'oppose' ở dạng chủ động đi thẳng với tân ngữ, không thêm 'to/against'");
            }

            return RecipeHelpers.CrossProduct($"PREP-{level}", subjects, items, (subj, item, idx) =>
                new GeneratedSeedDraft(
                    $"PREP-{level}-{idx:00}",
                    $"{subj} ___ {item.Rest}",
                    $"{item.RuleVi}; vì vậy đáp án đúng là '{item.Correct}'.",
                    item.Correct,
                    item.Distractors));
        }
    }
}
