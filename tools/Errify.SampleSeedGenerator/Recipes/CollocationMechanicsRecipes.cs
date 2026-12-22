using Errify.QuestionBank.Domain.Enums;
using Errify.SampleSeedGenerator.Core;
using Errify.SampleSeedGenerator.Lexicon;

namespace Errify.SampleSeedGenerator.Recipes;

public static class CollocationMechanicsRecipes
{
    public static IReadOnlyList<IPatternRecipe> All() =>
    [
        new CollocationErrorRecipe(),
        new FalseFriendWordChoiceRecipe(),
        new SpellingErrorRecipe()
    ];

    // 36. COLLOCATION_ERROR
    private sealed class CollocationErrorRecipe : IPatternRecipe
    {
        public string PatternCode => "COLLOCATION_ERROR";

        private sealed record Item(string Correct, string Rest, string[] Distractors, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("made a mistake", "on the first math question.", ["did a mistake", "took a mistake"], "Kết hợp từ chuẩn là 'make a mistake', không dùng 'do a mistake'"),
                    new("does homework", "every evening after dinner.", ["makes homework", "takes homework"], "Kết hợp từ chuẩn là 'do homework', không dùng 'make homework'"),
                    new("took a photo", "of the sunset by the beach.", ["made a photo", "did a photo"], "Chụp ảnh dùng kết hợp từ tự nhiên 'take a photo'"),
                    new("made a decision", "to join the English club.", ["did a decision", "got a decision"], "Ra quyết định dùng 'make a decision'"),
                    new("had a shower", "right after the morning jog.", ["made a shower", "did a shower"], "Tắm vòi sen dùng kết hợp 'have/take a shower', không dùng 'make/do'")
                ],
                ContentLevel.A2 =>
                [
                    new("caught a cold", "after walking home in heavy rain.", ["took a cold", "did a cold"], "Bị cảm lạnh dùng kết hợp tự nhiên 'catch a cold'"),
                    new("paid attention", "to every safety rule in the lab.", ["gave attention", "made attention"], "Chú ý dùng kết hợp từ cố định 'pay attention'"),
                    new("made progress", "in speaking English this semester.", ["did progress", "took progress"], "Tiến bộ dùng 'make progress', không dùng 'do progress'"),
                    new("kept a promise", "to help the neighbor move.", ["held a promise", "did a promise"], "Giữ lời hứa dùng kết hợp chuẩn 'keep a promise'"),
                    new("missed the train", "by less than two minutes.", ["lost the train", "failed the train"], "Lỡ tàu/xe dùng 'miss the train', không dùng 'lose the train'")
                ],
                ContentLevel.B1 =>
                [
                    new("conducted a survey", "among five hundred online shoppers.", ["made a survey", "built a survey", "took a survey"], "Thực hiện khảo sát dùng kết hợp trang trọng 'conduct a survey'"),
                    new("met the deadline", "despite unexpected shipping delays.", ["reached the deadline", "caught the deadline", "did the deadline"], "Kịp hạn chót dùng kết hợp chuẩn 'meet the deadline'"),
                    new("raised a question", "about the new overtime policy.", ["lifted a question", "rose a question", "made a question"], "Nêu câu hỏi/vấn đề dùng 'raise a question'"),
                    new("reached an agreement", "with the regional distributor yesterday.", ["arrived an agreement", "did an agreement", "took an agreement"], "Đạt thỏa thuận dùng kết hợp từ chuẩn 'reach an agreement'"),
                    new("faced heavy rain", "while driving across the mountain pass.", ["faced strong rain", "faced big rain", "faced tall rain"], "Mưa lớn dùng kết hợp tự nhiên 'heavy rain', không dùng 'strong/big rain'")
                ],
                ContentLevel.B2 =>
                [
                    new("voiced strong opposition", "to the proposed customs surcharge.", ["voiced heavy opposition", "voiced tall opposition", "voiced big opposition"], "Phản đối mạnh mẽ dùng kết hợp tự nhiên 'strong opposition'"),
                    new("drew a distinction", "between cyclical and structural inflation.", ["painted a distinction", "did a distinction", "took a distinction"], "Phân biệt rạch ròi dùng kết hợp chuẩn 'draw a distinction'"),
                    new("incurred substantial losses", "when freight rates doubled overnight.", ["made substantial losses", "did substantial losses", "took substantial losses"], "Chịu tổn thất tài chính dùng kết hợp học thuật 'incur losses'"),
                    new("struck a balance", "between rapid growth and risk control.", ["hit a balance", "did a balance", "made a balance"], "Đạt sự cân bằng dùng thành ngữ/kết hợp chuẩn 'strike a balance'"),
                    new("posed a serious threat", "to legacy retail margins.", ["put a serious threat", "did a serious threat", "made a serious threat"], "Gây ra mối đe dọa dùng kết hợp chuẩn 'pose a threat'")
                ],
                ContentLevel.C1 =>
                [
                    new("wielded considerable influence", "over multilateral tariff negotiations.", ["held heavy influence", "did considerable influence", "made considerable influence"], "Có ảnh hưởng lớn dùng kết hợp trang trọng 'wield influence'"),
                    new("harbored deep reservations", "about deploying opaque scoring models.", ["kept heavy reservations", "did deep reservations", "made deep reservations"], "Ôm ấp sự dè dặt/nghi ngại dùng kết hợp chuẩn 'harbor reservations'"),
                    new("bridged the gap", "between academic theory and municipal practice.", ["closed the river", "did the gap", "made the gap"], "Thu hẹp khoảng cách dùng kết hợp tự nhiên 'bridge the gap'"),
                    new("elicited sharp criticism", "from independent parliamentary observers.", ["did sharp criticism", "made sharp criticism", "took sharp criticism"], "Vấp phải/gợi lên chỉ trích dùng kết hợp chuẩn 'elicit criticism'"),
                    new("set a binding precedent", "for cross-border environmental litigation.", ["did a binding precedent", "made a binding precedent", "put a binding precedent"], "Tạo tiền lệ dùng kết hợp pháp lý chuẩn 'set a precedent'")
                ],
                ContentLevel.C2 =>
                [
                    new("exerted downward pressure", "on sovereign borrowing spreads.", ["did downward pressure", "made downward pressure", "pushed downward pressure"], "Tạo áp lực giảm dùng kết hợp kinh tế học chuẩn 'exert downward pressure'"),
                    new("mounted a vigorous defense", "of judicial independence at the hearing.", ["did a vigorous defense", "built a vigorous defense", "took a vigorous defense"], "Thực hiện sự bảo vệ mạnh mẽ dùng kết hợp chuẩn 'mount a defense'"),
                    new("allayed lingering fears", "of systemic banking contagion.", ["cured lingering fears", "did lingering fears", "made lingering fears"], "Xoa dịu nỗi lo dùng kết hợp học thuật 'allay fears'"),
                    new("cast serious doubt", "on the validity of the restated accounts.", ["threw serious doubt", "did serious doubt", "made serious doubt"], "Đặt nghi vấn nghiêm trọng dùng kết hợp chuẩn 'cast doubt on'"),
                    new("forged a lasting consensus", "across competing regulatory jurisdictions.", ["did a lasting consensus", "cooked a lasting consensus", "took a lasting consensus"], "Xây dựng sự đồng thuận bền vững dùng kết hợp chuẩn 'forge a consensus'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"COLL-{level}", subjects, items, (subj, item, idx) =>
                new GeneratedSeedDraft(
                    $"COLL-{level}-{idx:00}",
                    $"{subj} ___ {item.Rest}",
                    $"{item.RuleVi}; vì vậy đáp án tự nhiên và chính xác là '{item.Correct}'.",
                    item.Correct,
                    item.Distractors));
        }
    }

    // 37. FALSE_FRIEND_WORD_CHOICE
    private sealed class FalseFriendWordChoiceRecipe : IPatternRecipe
    {
        public string PatternCode => "FALSE_FRIEND_WORD_CHOICE";

        private sealed record Item(string BeforeBlank, string Correct, string AfterBlank, string[] Distractors, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("wants to", "borrow", "a dictionary from the school library.", ["lend", "give"], "'borrow' là mượn từ ai/nơi nào; 'lend' là cho mượn"),
                    new("will", "tell", "us the good news after class.", ["say", "speak"], "Khi có tân ngữ chỉ người trực tiếp ('us'), dùng 'tell' thay vì 'say'"),
                    new("likes to", "watch", "football matches on television.", ["look", "see"], "Xem màn hình/trận đấu đang diễn ra dùng 'watch'"),
                    new("plans to", "bring", "some fresh fruit to the picnic here.", ["take", "carry"], "Mang tới chỗ người nói dùng 'bring'"),
                    new("can", "lend", "me an umbrella until tomorrow.", ["borrow", "rent"], "Cho ai mượn dùng 'lend', không nhầm sang 'borrow'")
                ],
                ContentLevel.A2 =>
                [
                    new("did not", "remember", "to lock the bicycle before entering.", ["remind", "memorize"], "Tự nhớ làm gì dùng 'remember'; 'remind' là nhắc nhở người khác"),
                    new("hopes to", "win", "first prize in the photography contest.", ["beat", "earn"], "Giành giải thưởng dùng 'win'; 'beat' dùng trước đối thủ"),
                    new("needs to", "check", "the train timetable before leaving.", ["control", "command"], "Kiểm tra thông tin dùng 'check', không dịch sát thành 'control'"),
                    new("decided to", "rent", "a small motorbike for the coastal trip.", ["borrow", "lend"], "Thuê phương tiện/nhà ở phổ biến dùng 'rent' (tránh nhầm 'borrow' là mượn miễn phí)"),
                    new("asked the guide to", "explain", "the history of the old bridge.", ["tell", "say"], "Giải thích một chủ đề dùng 'explain'")
                ],
                ContentLevel.B1 =>
                [
                    new("reminded the staff that", "actual", "shipping costs were higher than estimated.", ["current", "present", "now"], "'actual' nghĩa là thực tế (không nhầm với 'hiện tại' là 'current')"),
                    new("noticed that the team's", "morale", "improved after the bonus announcement.", ["moral", "morals", "morality"], "'morale' là tinh thần/nhuệ khí tập thể, khác với 'moral' (đạo đức)"),
                    new("chose an", "economical", "delivery route that cut fuel costs by twenty percent.", ["economic", "economy", "economize"], "'economical' nghĩa là tiết kiệm, khác với 'economic' (thuộc về kinh tế)"),
                    new("warned that the", "effect", "of the delay would last all week.", ["affect", "effective", "effectively"], "Ở vị trí danh từ cần 'effect' (tác động); 'affect' là động từ"),
                    new("checked the", "receipt", "to verify the exact tax amount.", ["recipe", "receive", "reception"], "'receipt' là hóa đơn biên nhận; 'recipe' là công thức nấu ăn")
                ],
                ContentLevel.B2 =>
                [
                    new("confirmed that the policy is", "complementary", "to existing safety rules.", ["complimentary", "compliment", "complement"], "'complementary' nghĩa là bổ trợ lẫn nhau; 'complimentary' nghĩa là miễn phí/khen ngợi"),
                    new("assured investors that the dip would not", "affect", "annual dividends.", ["effect", "effective", "affection"], "Ở vị trí động từ (tác động lên) phải dùng 'affect', không nhầm với danh từ 'effect'"),
                    new("kept the", "principal", "risk factors at the top of the memo.", ["principle", "principally", "principles"], "Tính từ mang nghĩa 'chính/chủ yếu' là 'principal'; 'principle' là nguyên tắc"),
                    new("maintained a", "discreet", "silence during the confidential merger talks.", ["discrete", "discretion", "discretely"], "'discreet' nghĩa là kín đáo/thận trọng; 'discrete' nghĩa là rời rạc/tách biệt"),
                    new("reviewed the", "personnel", "records before approving promotions.", ["personal", "personally", "personality"], "'personnel' nghĩa là nhân sự; 'personal' nghĩa là cá nhân")
                ],
                ContentLevel.C1 =>
                [
                    new("sought", "disinterested", "experts with no financial stake in the verdict.", ["uninterested", "disinterest", "uninteresting"], "'disinterested' nghĩa là công tâm/vô tư (không tư lợi); 'uninterested' là không quan tâm"),
                    new("noted that the clause", "implies", "stricter oversight without stating it explicitly.", ["infers", "implicates", "imports"], "Văn bản/người nói ngụ ý dùng 'imply'; người đọc suy luận mới dùng 'infer'"),
                    new("warned that the sanction could", "elicit", "retaliatory tariffs from partners.", ["illicit", "elicitly", "elicitation"], "Động từ 'elicit' nghĩa là khơi gợi/dẫn tới phản ứng; 'illicit' là tính từ (bất hợp pháp)"),
                    new("cited an", "eminent", "constitutional scholar in the opening footnote.", ["imminent", "immanent", "emanate"], "'eminent' nghĩa là lỗi lạc/danh tiếng; 'imminent' nghĩa là sắp xảy ra"),
                    new("refused to", "censure", "the whistleblower without an inquiry.", ["censor", "sensor", "census"], "'censure' nghĩa là khiển trách chính thức; 'censor' nghĩa là kiểm duyệt nội dung")
                ],
                ContentLevel.C2 =>
                [
                    new("argued that the reform would", "mitigate", "systemic risk rather than eliminate it.", ["militate", "migrate", "meditate"], "'mitigate' nghĩa là giảm nhẹ rủi ro; không nhầm với 'militate' (tác động chống lại)"),
                    new("pointed out that the rule was", "proscribed", "under the 1994 bilateral charter.", ["prescribed", "inscribed", "subscribed"], "'proscribe' nghĩa là nghiêm cấm; 'prescribe' nghĩa là quy định/kê đơn"),
                    new("distinguished between", "venial", "clerical slips and deliberate fraud.", ["venal", "verbal", "vernal"], "'venial' nghĩa là lỗi nhỏ có thể bỏ qua; 'venal' nghĩa là tham nhũng/hám lợi"),
                    new("cautioned against", "tortuous", "legal reasoning that obscures plain statutory text.", ["torturous", "torture", "tortuously"], "'tortuous' nghĩa là quanh co/rắc rối; 'torturous' nghĩa là gây đau đớn/tra tấn"),
                    new("observed that the two verdicts were", "disparate", "in both scope and evidentiary weight.", ["desperate", "disperse", "disparity"], "'disparate' nghĩa là khác biệt hoàn toàn; không nhầm với 'desperate' (tuyệt vọng)")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"FALS-{level}", subjects, items, (subj, item, idx) =>
                new GeneratedSeedDraft(
                    $"FALS-{level}-{idx:00}",
                    $"{subj} {item.BeforeBlank} ___ {item.AfterBlank}",
                    $"{item.RuleVi}; vì vậy từ đúng ngữ cảnh là '{item.Correct}'.",
                    item.Correct,
                    item.Distractors));
        }
    }

    // 38. SPELLING_ERROR
    private sealed class SpellingErrorRecipe : IPatternRecipe
    {
        public string PatternCode => "SPELLING_ERROR";

        private sealed record Item(string BeforeBlank, string Correct, string AfterBlank, string[] Distractors, string RuleVi);

        public IReadOnlyList<GeneratedSeedDraft> BuildForLevel(ContentLevel level)
        {
            IReadOnlyList<string> subjects = SharedSubjects.SingularHuman(level);
            Item[] items = level switch
            {
                ContentLevel.A1 =>
                [
                    new("will visit the library on", "Wednesday", "afternoon.", ["Wenesday", "Wednsday"], "Chính tả chuẩn của thứ Tư là 'Wednesday' (có chữ 'd' câm)"),
                    new("wrote a friendly note to a", "friend", "in Hanoi.", ["freind", "frend"], "Quy tắc chính tả chuẩn: 'friend' viết 'ie', không phải 'ei'"),
                    new("stayed home", "because", "of the heavy afternoon rain.", ["becuase", "becouse"], "Chính tả đúng của liên từ 'vì' là 'because'"),
                    new("bought a", "beautiful", "notebook at the corner store.", ["beautifull", "beatiful"], "Hậu tố '-ful' chỉ có một chữ 'l' nên viết là 'beautiful'"),
                    new("is", "writing", "a short postcard right now.", ["writting", "writeing"], "Động từ 'write' bỏ 'e' thêm '-ing', không nhân đôi 't': 'writing'")
                ],
                ContentLevel.A2 =>
                [
                    new("plans to", "receive", "the parcel before five o'clock.", ["recieve", "receve"], "Sau chữ 'c' viết 'ei' ('i before e except after c') nên đúng là 'receive'"),
                    new("booked", "separate", "rooms for the two tour groups.", ["seperate", "seperat"], "Chính tả đúng có chữ 'a' ở giữa: 'separate'"),
                    new("checked the", "calendar", "for the upcoming public holiday.", ["calender", "calandar"], "Từ chỉ lịch viết tận cùng bằng '-ar': 'calendar'"),
                    new("met a", "definitely", "helpful clerk at the station.", ["definately", "definitly"], "Xuất phát từ 'finite', chính tả chuẩn là 'definitely'"),
                    new("brought an", "umbrella", "because the forecast warned of rain.", ["umberella", "umbrela"], "Chính tả chuẩn có hai chữ 'l': 'umbrella'")
                ],
                ContentLevel.B1 =>
                [
                    new("arranged", "accommodation", "for twelve visiting engineers.", ["accomodation", "acommodation", "accommadation"], "'accommodation' viết gấp đôi cả 'c' và 'm'"),
                    new("received a", "recommendation", "from the regional director.", ["recomendation", "reccommendation", "recommendasion"], "'recommendation' có một chữ 'c' và hai chữ 'm'"),
                    new("scheduled routine", "maintenance", "for the warehouse forklifts.", ["maintainance", "maintenence", "maintanance"], "Dù động từ là 'maintain', danh từ viết chuẩn là 'maintenance'"),
                    new("checked the", "occurrence", "of billing errors last month.", ["occurence", "occurrance", "ocurence"], "'occurrence' viết gấp đôi 'c' và 'r' cùng đuôi '-ence'"),
                    new("attended a", "business", "workshop on export documentation.", ["buisness", "busness", "bussiness"], "Chính tả chuẩn của 'business' là 'b-u-s-i-n-e-s-s'")
                ],
                ContentLevel.B2 =>
                [
                    new("drafted a", "questionnaire", "for regional supply-chain partners.", ["questionaire", "questionnare", "questonnaire"], "'questionnaire' có hai chữ 'n'"),
                    new("maintained strict", "surveillance", "over cross-border customs logs.", ["surveilance", "survellance", "survaillance"], "Chính tả chuẩn có 'ei' và hai chữ 'l': 'surveillance'"),
                    new("submitted an", "independent", "assessment of quarterly liquidity.", ["independant", "indepentent", "indipendent"], "Tất cả nguyên âm cuối đều là 'e': 'independent'"),
                    new("acknowledged the", "privilege", "of chairing the audit committee.", ["privelege", "priviledge", "privilige"], "'privilege' viết 'i-l-e-g-e', không có chữ 'd'"),
                    new("negotiated a", "guarantee", "covering ninety-nine percent uptime.", ["gaurantee", "guarentee", "garantee"], "Chính tả chuẩn bắt đầu bằng 'gua-': 'guarantee'")
                ],
                ContentLevel.C1 =>
                [
                    new("questioned the", "bureaucracy", "delaying clean-energy permits.", ["bureacracy", "beaurocracy", "burocracy"], "Chính tả chuẩn bắt đầu bằng 'bureau-': 'bureaucracy'"),
                    new("emphasized", "conscientious", "stewardship of public archives.", ["consciencious", "concientious", "conscientous"], "'conscientious' giữ gốc 'science' + '-tious'"),
                    new("reviewed the", "millennium", "development targets in historical context.", ["millenium", "milennium", "millennuim"], "'millennium' có hai chữ 'l' và hai chữ 'n'"),
                    new("cited a", "consensus", "among forty climate modelers.", ["concensus", "consencus", "consenssus"], "'consensus' viết bằng 's' ở cả hai vị trí, không phải 'c'"),
                    new("criticized the", "liaison", "breakdown between ministries.", ["liason", "liaision", "leaison"], "Chính tả chuẩn có hai chữ 'i': 'liaison'")
                ],
                ContentLevel.C2 =>
                [
                    new("refused to", "supersede", "settled appellate jurisprudence lightly.", ["supercede", "superceed", "supersed"], "'supersede' là từ duy nhất trong nhóm kết thúc bằng '-sede'"),
                    new("authored a", "sacrilegious", "critique of orthodox monetary dogma.", ["sacreligious", "sacrilegous", "sacriligious"], "'sacrilegious' viết 'i-l-e', khác với 'religious'"),
                    new("scrutinized the", "idiosyncrasy", "of nineteenth-century clearing rules.", ["idiosyncracy", "ideosyncrasy", "idiosincrasy"], "'idiosyncrasy' tận cùng bằng '-sy', không phải '-cy'"),
                    new("delivered an", "unequivocal", "rebuttal to the sovereign default thesis.", ["unequivelocal", "unequivocol", "uneqivocal"], "Chính tả chuẩn là 'unequivocal'"),
                    new("avoided", "superfluous", "clauses in the bilateral arbitration text.", ["superflous", "superfluos", "superfluious"], "Chính tả chuẩn có 'u-o-u-s': 'superfluous'")
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(level))
            };

            return RecipeHelpers.CrossProduct($"SPEL-{level}", subjects, items, (subj, item, idx) =>
                new GeneratedSeedDraft(
                    $"SPEL-{level}-{idx:00}",
                    $"{subj} {item.BeforeBlank} ___ {item.AfterBlank}",
                    $"{item.RuleVi}; vì vậy đáp án viết đúng chính tả là '{item.Correct}'.",
                    item.Correct,
                    item.Distractors));
        }
    }
}
