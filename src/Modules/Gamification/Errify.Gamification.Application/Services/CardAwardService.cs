using Errify.Gamification.Application.Abstractions;
using Errify.Gamification.Contracts;
using Errify.Gamification.Domain.Entities;
using Errify.Gamification.Domain.Enums;

namespace Errify.Gamification.Application.Services;

public interface ICardAwardService
{
    Task<IReadOnlyList<CardDefinition>> EnsureCatalogSyncedAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UserCard>> EvaluateAndAwardAsync(
        Guid userId,
        GamificationProfile? profile,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AwardedCardContract>> AwardForErrorPatternsAsync(
        Guid userId,
        IReadOnlyList<string> errorPatternCodes,
        CancellationToken cancellationToken = default);
}

public static class DefaultCardCatalog
{
    private static readonly DateTimeOffset CatalogEpoch = new(2026, 11, 28, 0, 0, 0, TimeSpan.Zero);

    public static IReadOnlyList<CardDefinition> CreateDefaultDefinitions()
    {
        return
        [
            // 1. Thẻ Thành tựu Từ vựng (Vocabulary)
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000001"),
                "VOCAB_FIRST_STEP",
                "Khởi Đầu Từ Vựng",
                "Dành cho học viên bắt đầu hành trình mở rộng vốn từ tiếng Anh trên Errify.",
                CardCategory.Vocabulary,
                CardRarity.Common,
                "book",
                CardUnlockRuleType.MemberJoined,
                0,
                "Tự động mở khóa khi gia nhập Errify",
                CatalogEpoch),
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000002"),
                "VOCAB_HUNTER_100",
                "Thợ Săn Từ Mới",
                "Ghi nhận sự kiên trì tích lũy từ vựng và vượt mốc 100 điểm kinh nghiệm.",
                CardCategory.Vocabulary,
                CardRarity.Rare,
                "book",
                CardUnlockRuleType.TotalXp,
                100,
                "Đạt 100 XP từ các phiên luyện tập",
                CatalogEpoch),
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000003"),
                "VOCAB_LIVING_DICTIONARY",
                "Từ Điển Sống",
                "Trao cho người học sở hữu nền tảng từ vựng vững chắc với 500 XP trở lên.",
                CardCategory.Vocabulary,
                CardRarity.Epic,
                "book",
                CardUnlockRuleType.TotalXp,
                500,
                "Đạt 500 XP từ các phiên luyện tập",
                CatalogEpoch),

            // 2. Thẻ Thành tựu Ngữ pháp (Grammar)
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000004"),
                "GRAMMAR_FOUNDATION",
                "Nền Tảng Ngữ Pháp",
                "Chứng nhận hoàn thành phiên luyện tập đầu tiên và bắt đầu sửa lỗi ngữ pháp hệ thống.",
                CardCategory.Grammar,
                CardRarity.Common,
                "layers",
                CardUnlockRuleType.FirstSession,
                1,
                "Hoàn thành phiên luyện tập đầu tiên",
                CatalogEpoch),
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000005"),
                "GRAMMAR_GUARDIAN",
                "Người Gác Đền Ngữ Pháp",
                "Ghi nhận khả năng làm chủ cấu trúc câu, thì và mệnh đề sau khi đạt 200 XP.",
                CardCategory.Grammar,
                CardRarity.Rare,
                "layers",
                CardUnlockRuleType.TotalXp,
                200,
                "Đạt 200 XP từ các phiên luyện tập",
                CatalogEpoch),
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000006"),
                "GRAMMAR_ARCHITECT",
                "Kiến Trúc Sư Câu Chữ",
                "Danh hiệu cao cấp dành cho học viên đạt 800 XP với độ chính xác ngữ pháp ổn định.",
                CardCategory.Grammar,
                CardRarity.Legendary,
                "layers",
                CardUnlockRuleType.TotalXp,
                800,
                "Đạt 800 XP từ các phiên luyện tập",
                CatalogEpoch),

            // 3. Thẻ Phát âm & Chính tả (Pronunciation)
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000007"),
                "PRONUN_SHARP_EAR",
                "Tai Nghe Tinh Tường",
                "Khích lệ học viên luyện nghe và nhận diện chính tả chuẩn xác từ những bài đầu.",
                CardCategory.Pronunciation,
                CardRarity.Common,
                "mic",
                CardUnlockRuleType.TotalXp,
                50,
                "Đạt 50 XP từ các phiên luyện tập",
                CatalogEpoch),
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000008"),
                "PRONUN_PRECISION",
                "Chuẩn Mực Chính Tả",
                "Trao cho người học duy trì sự tỉ mỉ trong phát âm và chính tả đạt mốc 300 XP.",
                CardCategory.Pronunciation,
                CardRarity.Epic,
                "mic",
                CardUnlockRuleType.TotalXp,
                300,
                "Đạt 300 XP từ các phiên luyện tập",
                CatalogEpoch),

            // 4. Thẻ Chuỗi ngày (Streak)
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000009"),
                "STREAK_SPARK_1",
                "Ngọn Lửa Đầu Tiên",
                "Thắp sáng chuỗi ngày học đầu tiên của bạn trên hành trình cải thiện tiếng Anh.",
                CardCategory.Streak,
                CardRarity.Common,
                "flame",
                CardUnlockRuleType.HighestStreak,
                1,
                "Đạt chuỗi học 1 ngày liên tiếp",
                CatalogEpoch),
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000010"),
                "STREAK_STEADY_3",
                "Bền Bỉ 3 Ngày",
                "Duy trì thói quen luyện tập 3 ngày liên tục không gián đoạn.",
                CardCategory.Streak,
                CardRarity.Rare,
                "flame",
                CardUnlockRuleType.HighestStreak,
                3,
                "Đạt chuỗi học 3 ngày liên tiếp",
                CatalogEpoch),
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000011"),
                "STREAK_DISCIPLINE_7",
                "Kỷ Luật 7 Ngày",
                "Một tuần trọn vẹn giữ vững nhịp độ học tập và ôn lỗi sai mỗi ngày.",
                CardCategory.Streak,
                CardRarity.Epic,
                "flame",
                CardUnlockRuleType.HighestStreak,
                7,
                "Đạt chuỗi học 7 ngày liên tiếp",
                CatalogEpoch),
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000012"),
                "STREAK_LEGEND_30",
                "Huyền Thoại 30 Ngày",
                "Biểu tượng của sự kiên định phi thường với chuỗi 30 ngày học liên tiếp.",
                CardCategory.Streak,
                CardRarity.Legendary,
                "flame",
                CardUnlockRuleType.HighestStreak,
                30,
                "Đạt chuỗi học 30 ngày liên tiếp",
                CatalogEpoch),

            // 5. Thẻ Cột mốc (Milestone)
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000013"),
                "MILESTONE_PIONEER",
                "Thành Viên Errify",
                "Thẻ định danh chính thức ghi dấu thứ tự gia nhập cộng đồng học tiếng Anh từ lỗi sai.",
                CardCategory.Milestone,
                CardRarity.Rare,
                "award",
                CardUnlockRuleType.MemberJoined,
                0,
                "Tự động mở khóa khi gia nhập Errify",
                CatalogEpoch),
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000014"),
                "MILESTONE_XP_1000",
                "Chinh Phục 1.000 XP",
                "Cột mốc đáng tự hào dành cho những học viên vượt ngưỡng 1.000 điểm kinh nghiệm.",
                CardCategory.Milestone,
                CardRarity.Legendary,
                "award",
                CardUnlockRuleType.TotalXp,
                1000,
                "Đạt tổng 1.000 XP",
                CatalogEpoch),

            // 6. Thẻ Cộng đồng (Community)
            CardDefinition.Create(
                Guid.Parse("11111111-1111-4111-8111-000000000015"),
                "COMMUNITY_COMPANION",
                "Người Đồng Hành",
                "Ghi nhận tinh thần học tập tích cực và đồng hành cùng cộng đồng học viên Errify.",
                CardCategory.Community,
                CardRarity.Rare,
                "users",
                CardUnlockRuleType.TotalXp,
                150,
                "Đạt 150 XP và đồng hành cùng cộng đồng",
                CatalogEpoch),

            // 7. Thẻ Kiến thức Từ vựng (Vocabulary Knowledge Cards — nhận khi trả lời đúng câu hỏi)
            CardDefinition.Create(
                Guid.Parse("22222222-2222-4222-8222-000000000001"),
                "KNOW_VOCAB_WORD_FORM",
                "Từ Loại & Cấu Tạo Từ",
                "Phân biệt chính xác danh từ, động từ, tính từ và trạng từ dựa trên vị trí trong câu.",
                CardCategory.Vocabulary,
                CardRarity.Common,
                "book",
                CardUnlockRuleType.ErrorPatternMastery,
                1,
                "Trả lời đúng câu hỏi về Từ loại (Word Form)",
                CatalogEpoch,
                relatedErrorPatternCode: "WORD_FORM_ERROR",
                knowledgeSummary: "Quy tắc: Xác định vị trí chỗ trống trước khi chọn đuôi từ. Sau mạo từ 'a/an/the' hoặc tính từ là Danh từ (-tion, -ment, -ness); trước danh từ hoặc sau 'be' là Tính từ (-ful, -ive, -ous); bổ nghĩa cho động từ là Trạng từ (-ly).",
                exampleIncorrect: "She made a very success presentation yesterday.",
                exampleCorrect: "She made a very successful presentation yesterday.",
                studyTipVi: "Mẹo: Nhìn từ đứng ngay trước và ngay sau chỗ trống để chốt từ loại thay vì chỉ dịch nghĩa tiếng Việt."),
            CardDefinition.Create(
                Guid.Parse("22222222-2222-4222-8222-000000000002"),
                "KNOW_VOCAB_ADV_ADJ",
                "Trạng Từ vs Tính Từ",
                "Phân biệt khi nào dùng tính từ mô tả danh từ và khi nào dùng trạng từ mô tả hành động.",
                CardCategory.Vocabulary,
                CardRarity.Common,
                "book",
                CardUnlockRuleType.ErrorPatternMastery,
                1,
                "Trả lời đúng câu hỏi về Trạng từ & Tính từ",
                CatalogEpoch,
                relatedErrorPatternCode: "ADVERB_VS_ADJECTIVE_CONFUSION",
                knowledgeSummary: "Công thức: Dùng Tính từ sau động từ nối ('be', 'feel', 'look', 'seem', 'become'); dùng Trạng từ để bổ nghĩa cho động từ thường, tính từ hoặc cả câu. Lưu ý các ngoại lệ như 'fast', 'hard', 'well'.",
                exampleIncorrect: "He speaks English very fluent.",
                exampleCorrect: "He speaks English very fluently.",
                studyTipVi: "Lưu ý: Không dùng 'good' cho động từ thường — phải dùng 'well' (e.g. 'play well', 'speak well')."),
            CardDefinition.Create(
                Guid.Parse("22222222-2222-4222-8222-000000000003"),
                "KNOW_VOCAB_COLLOCATION",
                "Cụm Từ Cố Định (Collocations)",
                "Kết hợp đúng cặp động từ - danh từ tự nhiên như người bản xứ ('make a decision', 'do homework').",
                CardCategory.Vocabulary,
                CardRarity.Rare,
                "book",
                CardUnlockRuleType.ErrorPatternMastery,
                1,
                "Trả lời đúng câu hỏi về Collocations",
                CatalogEpoch,
                relatedErrorPatternCode: "COLLOCATION_ERROR",
                knowledgeSummary: "Quy tắc: Tiếng Anh dùng các cặp từ đi cố định theo thói quen bản xứ, không dịch từng từ. Ví dụ: 'make a mistake/decision/effort', 'do homework/research', 'take a break/photo', 'heavy rain', 'strong coffee'.",
                exampleIncorrect: "We need to do a decision before Friday.",
                exampleCorrect: "We need to make a decision before Friday.",
                studyTipVi: "Mẹo: Học từ mới theo cả cụm 2–3 từ thay vì học đơn lẻ từng từ."),
            CardDefinition.Create(
                Guid.Parse("22222222-2222-4222-8222-000000000004"),
                "KNOW_VOCAB_FALSE_FRIEND",
                "Từ Dễ Nhầm Nghĩa (Word Choice)",
                "Tránh nhầm lẫn các cặp từ gần giống nhau như 'borrow/lend', 'say/tell', 'affect/effect', 'economic/economical'.",
                CardCategory.Vocabulary,
                CardRarity.Epic,
                "book",
                CardUnlockRuleType.ErrorPatternMastery,
                1,
                "Trả lời đúng câu hỏi về Chọn từ theo ngữ cảnh",
                CatalogEpoch,
                relatedErrorPatternCode: "FALSE_FRIEND_WORD_CHOICE",
                knowledgeSummary: "Lưu ý: Nhiều cặp từ có nghĩa tiếng Việt gần giống nhưng ngữ cảnh dùng khác hẳn: 'borrow' (mượn từ ai) vs 'lend' (cho ai mượn); 'affect' (động từ: tác động) vs 'effect' (danh từ: hiệu quả); 'say' (nói điều gì) vs 'tell + O' (kể cho ai).",
                exampleIncorrect: "Can you borrow me your charger for an hour?",
                exampleCorrect: "Can you lend me your charger for an hour?",
                studyTipVi: "Mẹo: Kiểm tra tân ngữ đi sau động từ ('tell someone' vs 'say something') để chọn đúng từ."),
            CardDefinition.Create(
                Guid.Parse("22222222-2222-4222-8222-000000000005"),
                "KNOW_VOCAB_QUANTIFIERS",
                "Danh Từ Đếm Được & Lượng Từ",
                "Dùng chuẩn 'many/few' với danh từ đếm được số nhiều và 'much/little' với danh từ không đếm được.",
                CardCategory.Vocabulary,
                CardRarity.Rare,
                "book",
                CardUnlockRuleType.ErrorPatternMastery,
                1,
                "Trả lời đúng câu hỏi về Lượng từ & Danh từ",
                CatalogEpoch,
                relatedErrorPatternCode: "COUNTABLE_UNCOUNTABLE_QUANTIFIER_ERROR",
                knowledgeSummary: "Công thức: 'many / a few / fewer' + Danh từ đếm được số nhiều; 'much / a little / less' + Danh từ không đếm được ('information', 'advice', 'equipment', 'furniture', 'luggage'). Không thêm '-s' vào danh từ không đếm được.",
                exampleIncorrect: "I have many useful informations about the project.",
                exampleCorrect: "I have much useful information about the project.",
                studyTipVi: "Lưu ý: Các từ 'advice', 'information', 'news', 'furniture' luôn là không đếm được trong tiếng Anh."),
            CardDefinition.Create(
                Guid.Parse("22222222-2222-4222-8222-000000000006"),
                "KNOW_VOCAB_ED_ING_ADJ",
                "Tính Từ Đuôi -ed vs -ing",
                "Phân biệt tính từ chỉ cảm xúc của người (-ed) và tính từ mô tả bản chất sự vật/sự việc (-ing).",
                CardCategory.Vocabulary,
                CardRarity.Common,
                "book",
                CardUnlockRuleType.ErrorPatternMastery,
                1,
                "Trả lời đúng câu hỏi về Tính từ -ed / -ing",
                CatalogEpoch,
                relatedErrorPatternCode: "ED_ING_ADJECTIVE_CONFUSION",
                knowledgeSummary: "Quy tắc: Tính từ đuôi '-ed' ('bored', 'interested', 'excited', 'tired') diễn tả cảm giác của chủ thể bị tác động; tính từ đuôi '-ing' ('boring', 'interesting', 'exciting', 'tiring') mô tả đặc điểm gây ra cảm giác đó.",
                exampleIncorrect: "The lecture was so bored that I almost fell asleep.",
                exampleCorrect: "The lecture was so boring that I almost fell asleep.",
                studyTipVi: "Mẹo: Hỏi nhanh 'cảm thấy thế nào?' -> dùng '-ed'; 'gây ra cảm giác gì?' -> dùng '-ing'."),

            // 8. Thẻ Kiến thức Ngữ pháp (Grammar Knowledge Cards — nhận khi trả lời đúng câu hỏi)
            CardDefinition.Create(
                Guid.Parse("22222222-2222-4222-8222-000000000007"),
                "KNOW_GRAMMAR_PERFECT_PAST",
                "Hiện Tại Hoàn Thành vs Quá Khứ Đơn",
                "Chọn đúng giữa 'have/has + V3' và 'V2/ed' dựa trên mốc thời gian xác định hay trải nghiệm kéo dài đến hiện tại.",
                CardCategory.Grammar,
                CardRarity.Rare,
                "layers",
                CardUnlockRuleType.ErrorPatternMastery,
                1,
                "Trả lời đúng câu hỏi về Hiện tại hoàn thành & Quá khứ đơn",
                CatalogEpoch,
                relatedErrorPatternCode: "PERFECT_VS_PAST_SIMPLE",
                knowledgeSummary: "Công thức: Dùng Quá khứ đơn ('V2/ed') khi có mốc thời gian cụ thể đã kết thúc ('yesterday', 'last week', 'in 2022', 'ago'). Dùng Hiện tại hoàn thành ('have/has + V3') khi hành động không rõ mốc, mới xảy ra hoặc kéo dài tới nay ('since', 'for', 'already', 'yet', 'ever').",
                exampleIncorrect: "I have visited Da Nang last summer.",
                exampleCorrect: "I visited Da Nang last summer.",
                studyTipVi: "Lưu ý: Thấy 'yesterday / last ... / ago / in + năm quá khứ' thì không dùng 'have/has + V3'."),
            CardDefinition.Create(
                Guid.Parse("22222222-2222-4222-8222-000000000008"),
                "KNOW_GRAMMAR_PAST_ED",
                "Chia Động Từ Quá Khứ Đơn",
                "Ghi nhớ chia động từ có quy tắc sang đuôi '-ed' cho hành động đã kết thúc trong quá khứ.",
                CardCategory.Grammar,
                CardRarity.Common,
                "layers",
                CardUnlockRuleType.ErrorPatternMastery,
                1,
                "Trả lời đúng câu hỏi về Quá khứ đơn (-ed)",
                CatalogEpoch,
                relatedErrorPatternCode: "PAST_TENSE_MISSING_ED",
                knowledgeSummary: "Công thức: Câu khẳng định quá khứ đơn dùng 'S + V-ed / V2'. Chỉ khi có trợ động từ 'did / didn't' ở câu phủ định hoặc nghi vấn thì động từ chính mới quay về nguyên mẫu 'V1'.",
                exampleIncorrect: "They finish the report two hours ago.",
                exampleCorrect: "They finished the report two hours ago.",
                studyTipVi: "Mẹo: Kiểm tra cuối câu xem có dấu hiệu quá khứ ('ago', 'yesterday', 'last night') hay không."),
            CardDefinition.Create(
                Guid.Parse("22222222-2222-4222-8222-000000000009"),
                "KNOW_GRAMMAR_THIRD_PERSON_S",
                "Động Từ Ngôi Thứ 3 Số Ít",
                "Thêm '-s/-es' vào động từ thì Hiện tại đơn khi chủ ngữ là 'he / she / it' hoặc danh từ số ít.",
                CardCategory.Grammar,
                CardRarity.Common,
                "layers",
                CardUnlockRuleType.ErrorPatternMastery,
                1,
                "Trả lời đúng câu hỏi về Chia động từ ngôi thứ 3",
                CatalogEpoch,
                relatedErrorPatternCode: "THIRD_PERSON_S_MISSING",
                knowledgeSummary: "Công thức: Hiện tại đơn khẳng định: 'He / She / It / Danh từ số ít + V-s/es'. Trong câu phủ định/nghi vấn dùng 'does / doesn't + V1' (không thêm '-s' lần nữa).",
                exampleIncorrect: "My manager review all documents every morning.",
                exampleCorrect: "My manager reviews all documents every morning.",
                studyTipVi: "Lưu ý: Khi câu đã có 'does' hoặc 'doesn't', động từ chính giữ nguyên mẫu."),
            CardDefinition.Create(
                Guid.Parse("22222222-2222-4222-8222-000000000010"),
                "KNOW_GRAMMAR_ARTICLES",
                "Mạo Từ a / an / the",
                "Dùng đúng mạo từ trước danh từ đếm được số ít và danh từ đã xác định.",
                CardCategory.Grammar,
                CardRarity.Common,
                "layers",
                CardUnlockRuleType.ErrorPatternMastery,
                1,
                "Trả lời đúng câu hỏi về Mạo từ (Articles)",
                CatalogEpoch,
                relatedErrorPatternCode: "ARTICLE_MISSING",
                knowledgeSummary: "Quy tắc: Danh từ đếm được số ít không được đứng trơ một mình — phải có 'a/an/the' hoặc từ hạn định ('my', 'this', 'each'). Dùng 'a/an' khi nhắc lần đầu; dùng 'the' khi cả người nói và người nghe đều biết rõ đối tượng.",
                exampleIncorrect: "She bought new laptop for her remote job.",
                exampleCorrect: "She bought a new laptop for her remote job.",
                studyTipVi: "Mẹo: Luôn kiểm tra danh từ đếm được số ít có đi kèm 'a/an/the' hoặc tính từ sở hữu chưa."),
            CardDefinition.Create(
                Guid.Parse("22222222-2222-4222-8222-000000000011"),
                "KNOW_GRAMMAR_PREP_TIME",
                "Giới Từ Thời Gian in / on / at",
                "Phân biệt chuẩn giới từ thời gian từ khung lớn đến mốc cụ thể: 'in' (tháng/năm), 'on' (ngày/thứ), 'at' (giờ).",
                CardCategory.Grammar,
                CardRarity.Common,
                "layers",
                CardUnlockRuleType.ErrorPatternMastery,
                1,
                "Trả lời đúng câu hỏi về Giới từ thời gian",
                CatalogEpoch,
                relatedErrorPatternCode: "PREPOSITION_TIME_IN_ON_AT",
                knowledgeSummary: "Công thức kim tự tháp: 'in' + tháng/mùa/năm/buổi trong ngày ('in May', 'in 2026', 'in the morning'); 'on' + thứ/ngày cụ thể ('on Monday', 'on June 5th'); 'at' + giờ chính xác/dịp ('at 8:30', 'at night', 'at noon').",
                exampleIncorrect: "The meeting starts in 9:00 AM on Monday morning.",
                exampleCorrect: "The meeting starts at 9:00 AM on Monday morning.",
                studyTipVi: "Mẹo: Nhớ quy tắc 'in rộng -> on ngày -> at giờ'."),
            CardDefinition.Create(
                Guid.Parse("22222222-2222-4222-8222-000000000012"),
                "KNOW_GRAMMAR_PREP_PLACE",
                "Giới Từ Nơi Chốn in / on / at",
                "Dùng chính xác 'in' (bên trong không gian), 'on' (trên bề mặt) và 'at' (tại một điểm cụ thể).",
                CardCategory.Grammar,
                CardRarity.Common,
                "layers",
                CardUnlockRuleType.ErrorPatternMastery,
                1,
                "Trả lời đúng câu hỏi về Giới từ nơi chốn",
                CatalogEpoch,
                relatedErrorPatternCode: "PREPOSITION_PLACE_IN_ON_AT",
                knowledgeSummary: "Quy tắc: 'in' dùng cho không gian bao quanh, thành phố, quốc gia ('in Hanoi', 'in the box'); 'on' dùng cho bề mặt, tầng lầu, tuyến đường ('on the desk', 'on the 2nd floor'); 'at' dùng cho điểm/địa chỉ cụ thể ('at the station', 'at 15 Le Loi St').",
                exampleIncorrect: "Please leave the signed contract at the table.",
                exampleCorrect: "Please leave the signed contract on the table.",
                studyTipVi: "Mẹo: Hình dung vật đang ở bên trong ('in'), chạm bề mặt ('on'), hay tại một tọa độ ('at')."),
            CardDefinition.Create(
                Guid.Parse("22222222-2222-4222-8222-000000000013"),
                "KNOW_GRAMMAR_GERUND_INF",
                "Danh Động Từ (V-ing) vs To-V",
                "Nắm vững nhóm động từ đi với 'V-ing' ('enjoy', 'avoid', 'suggest') và nhóm đi với 'to + V' ('decide', 'plan', 'hope').",
                CardCategory.Grammar,
                CardRarity.Rare,
                "layers",
                CardUnlockRuleType.ErrorPatternMastery,
                1,
                "Trả lời đúng câu hỏi về V-ing và To-V",
                CatalogEpoch,
                relatedErrorPatternCode: "GERUND_VS_INFINITIVE_ERROR",
                knowledgeSummary: "Công thức: Sau 'enjoy, avoid, finish, mind, suggest, keep, practice' và sau mọi giới từ -> phải dùng 'V-ing'. Sau 'want, decide, hope, plan, agree, promise, refuse' -> phải dùng 'to + V'.",
                exampleIncorrect: "She enjoys to listen to podcasts while commuting.",
                exampleCorrect: "She enjoys listening to podcasts while commuting.",
                studyTipVi: "Lưu ý: Sau giới từ ('about', 'of', 'for', 'without', 'look forward to') luôn dùng 'V-ing'."),
            CardDefinition.Create(
                Guid.Parse("22222222-2222-4222-8222-000000000014"),
                "KNOW_GRAMMAR_CONDITIONAL",
                "Câu Điều Kiện (Conditionals)",
                "Phối hợp đúng thì giữa mệnh đề 'If' và mệnh đề chính ở câu điều kiện loại 1, 2 và 3.",
                CardCategory.Grammar,
                CardRarity.Epic,
                "layers",
                CardUnlockRuleType.ErrorPatternMastery,
                1,
                "Trả lời đúng câu hỏi về Câu điều kiện",
                CatalogEpoch,
                relatedErrorPatternCode: "CONDITIONAL_TENSE_MISMATCH",
                knowledgeSummary: "Công thức: Loại 1: 'If + S + V(hiện tại), S + will + V1'. Loại 2 (trái hiện tại): 'If + S + V2/were, S + would + V1'. Loại 3 (trái quá khứ): 'If + S + had + V3, S + would have + V3'. Không dùng 'will/would' ngay trong mệnh đề 'If'.",
                exampleIncorrect: "If I would have more time, I would learn Japanese.",
                exampleCorrect: "If I had more time, I would learn Japanese.",
                studyTipVi: "Lưu ý: Mệnh đề 'If' lùi 1 thì so với thực tế và không chứa 'will' hay 'would'."),
            CardDefinition.Create(
                Guid.Parse("22222222-2222-4222-8222-000000000015"),
                "KNOW_GRAMMAR_PASSIVE",
                "Câu Bị Động (Passive Voice)",
                "Đảm bảo đủ cả trợ động từ 'be' chia theo thì và phân từ hai 'V3/ed' khi chủ ngữ chịu tác động.",
                CardCategory.Grammar,
                CardRarity.Rare,
                "layers",
                CardUnlockRuleType.ErrorPatternMastery,
                1,
                "Trả lời đúng câu hỏi về Câu bị động",
                CatalogEpoch,
                relatedErrorPatternCode: "PASSIVE_MISSING_BE_OR_V3",
                knowledgeSummary: "Công thức cốt lõi: 'S + be (chia theo thì) + V3/ed (+ by O)'. Thiếu 'be' hoặc giữ nguyên 'V1' đều làm câu bị động sai ngữ pháp.",
                exampleIncorrect: "The new software was release last Tuesday.",
                exampleCorrect: "The new software was released last Tuesday.",
                studyTipVi: "Mẹo: Khi chủ ngữ là sự vật không tự thực hiện hành động, kiểm tra ngay cấu trúc 'be + V3'."),
            CardDefinition.Create(
                Guid.Parse("22222222-2222-4222-8222-000000000016"),
                "KNOW_GRAMMAR_RELATIVE",
                "Mệnh Đề Quan Hệ (Relative Clauses)",
                "Chọn đúng đại từ quan hệ 'who' (người), 'which' (vật), 'whose' (sở hữu), 'where' (nơi chốn) và 'that'.",
                CardCategory.Grammar,
                CardRarity.Epic,
                "layers",
                CardUnlockRuleType.ErrorPatternMastery,
                1,
                "Trả lời đúng câu hỏi về Mệnh đề quan hệ",
                CatalogEpoch,
                relatedErrorPatternCode: "RELATIVE_PRONOUN_CONFUSION",
                knowledgeSummary: "Quy tắc: 'who' thay cho người, 'which' thay cho vật, 'whose + N' chỉ sở hữu. Không dùng 'that' sau dấu phẩy (mệnh đề không xác định) hoặc ngay sau giới từ.",
                exampleIncorrect: "The colleague which helped me yesterday is from Hanoi.",
                exampleCorrect: "The colleague who helped me yesterday is from Hanoi.",
                studyTipVi: "Lưu ý: Thấy dấu phẩy trước đại từ quan hệ -> không dùng 'that', phải dùng 'who' hoặc 'which'.")
        ];
    }
}

public sealed class CardAwardService : ICardAwardService
{
    private readonly ICardRepository _cardRepository;
    private readonly IGamificationUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public CardAwardService(
        ICardRepository cardRepository,
        IGamificationUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _cardRepository = cardRepository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<CardDefinition>> EnsureCatalogSyncedAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<CardDefinition> existing = await _cardRepository
            .GetAllDefinitionsAsync(cancellationToken)
            .ConfigureAwait(false);

        HashSet<string> existingCodes = existing
            .Select(static d => d.Code)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        List<CardDefinition> missing = DefaultCardCatalog
            .CreateDefaultDefinitions()
            .Where(d => !existingCodes.Contains(d.Code))
            .ToList();

        if (missing.Count == 0)
        {
            return existing;
        }

        await _cardRepository.AddDefinitionsAsync(missing, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        List<CardDefinition> combined = new(existing.Count + missing.Count);
        combined.AddRange(existing);
        combined.AddRange(missing);
        return combined;
    }

    public async Task<IReadOnlyList<UserCard>> EvaluateAndAwardAsync(
        Guid userId,
        GamificationProfile? profile,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            return [];
        }

        IReadOnlyList<CardDefinition> definitions = await EnsureCatalogSyncedAsync(cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<UserCard> existingCards = await _cardRepository
            .GetUserCardsAsync(userId, cancellationToken)
            .ConfigureAwait(false);

        HashSet<Guid> ownedCardIds = existingCards.Select(static c => c.CardDefinitionId).ToHashSet();
        List<UserCard> newlyAwarded = [];
        DateTimeOffset now = _timeProvider.GetUtcNow();
        bool hasChanges = false;

        foreach (CardDefinition definition in definitions)
        {
            if (definition.UnlockRuleType == CardUnlockRuleType.ErrorPatternMastery)
            {
                continue;
            }

            if (ownedCardIds.Contains(definition.Id))
            {
                continue;
            }

            if (!IsEligible(definition, profile))
            {
                continue;
            }

            long recipientNumber = definition.IssueNextRecipientNumber();
            UserCard awarded = UserCard.Create(
                Guid.NewGuid(),
                userId,
                definition.Id,
                recipientNumber,
                now);

            await _cardRepository.AddUserCardAsync(awarded, cancellationToken).ConfigureAwait(false);
            ownedCardIds.Add(definition.Id);
            newlyAwarded.Add(awarded);
            hasChanges = true;
        }

        if (hasChanges)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return newlyAwarded;
    }

    public async Task<IReadOnlyList<AwardedCardContract>> AwardForErrorPatternsAsync(
        Guid userId,
        IReadOnlyList<string> errorPatternCodes,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || errorPatternCodes is null || errorPatternCodes.Count == 0)
        {
            return [];
        }

        HashSet<string> normalizedPatterns = errorPatternCodes
            .Where(static code => !string.IsNullOrWhiteSpace(code))
            .Select(static code => code.Trim().ToUpperInvariant())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (normalizedPatterns.Count == 0)
        {
            return [];
        }

        IReadOnlyList<CardDefinition> definitions = await EnsureCatalogSyncedAsync(cancellationToken)
            .ConfigureAwait(false);

        List<CardDefinition> matchedDefinitions = definitions
            .Where(d =>
                d.UnlockRuleType == CardUnlockRuleType.ErrorPatternMastery &&
                !string.IsNullOrWhiteSpace(d.RelatedErrorPatternCode) &&
                normalizedPatterns.Contains(d.RelatedErrorPatternCode))
            .ToList();

        if (matchedDefinitions.Count == 0)
        {
            return [];
        }

        IReadOnlyList<UserCard> existingCards = await _cardRepository
            .GetUserCardsAsync(userId, cancellationToken)
            .ConfigureAwait(false);

        Dictionary<Guid, UserCard> ownedByCardId = existingCards.ToDictionary(static c => c.CardDefinitionId);
        List<AwardedCardContract> awardedResults = new(matchedDefinitions.Count);
        DateTimeOffset now = _timeProvider.GetUtcNow();

        foreach (CardDefinition definition in matchedDefinitions)
        {
            if (ownedByCardId.TryGetValue(definition.Id, out UserCard? existing))
            {
                existing.IncrementQuantity(now);
                awardedResults.Add(new AwardedCardContract(
                    definition.Id,
                    definition.Code,
                    definition.Title,
                    definition.Description,
                    (int)definition.Category,
                    (int)definition.Rarity,
                    definition.IconKey,
                    IsFirstTime: false,
                    NewQuantity: existing.Quantity,
                    RecipientNumber: existing.RecipientNumber));
            }
            else
            {
                long recipientNumber = definition.IssueNextRecipientNumber();
                UserCard created = UserCard.Create(
                    Guid.NewGuid(),
                    userId,
                    definition.Id,
                    recipientNumber,
                    now);

                await _cardRepository.AddUserCardAsync(created, cancellationToken).ConfigureAwait(false);
                ownedByCardId[definition.Id] = created;

                awardedResults.Add(new AwardedCardContract(
                    definition.Id,
                    definition.Code,
                    definition.Title,
                    definition.Description,
                    (int)definition.Category,
                    (int)definition.Rarity,
                    definition.IconKey,
                    IsFirstTime: true,
                    NewQuantity: created.Quantity,
                    RecipientNumber: created.RecipientNumber));
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return awardedResults;
    }

    private static bool IsEligible(CardDefinition definition, GamificationProfile? profile)
    {
        return definition.UnlockRuleType switch
        {
            CardUnlockRuleType.MemberJoined => true,
            CardUnlockRuleType.FirstSession => profile is not null && (profile.TotalXp > 0 || profile.HighestStreak >= 1 || profile.LastActiveDateUtc.HasValue),
            CardUnlockRuleType.TotalXp => profile is not null && profile.TotalXp >= definition.UnlockThreshold,
            CardUnlockRuleType.HighestStreak => profile is not null && profile.HighestStreak >= definition.UnlockThreshold,
            _ => false
        };
    }
}
