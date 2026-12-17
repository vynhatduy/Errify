using Errify.ErrorAnalysis.Contracts;

namespace Errify.AIIntegration.Application.Tutor;

public sealed record TutorPromptContext(
    Guid SessionId,
    string QuestionContent,
    string ContentLevel,
    IReadOnlyList<string> QuestionErrorPatterns,
    IReadOnlyList<UserTopErrorContract> UserErrorHistory,
    string ToneMode,
    string ExplanationLanguage);

public static class TutorPromptBuilder
{
    public static string BuildSystemPrompt(TutorPromptContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        string personaInstruction = ResolvePersonaInstruction(context.ToneMode);
        string languageLabel = ResolveLanguageLabel(context.ExplanationLanguage);
        string questionPatterns = context.QuestionErrorPatterns.Count > 0
            ? string.Join(", ", context.QuestionErrorPatterns)
            : "GENERAL_GRAMMAR";

        string historySummary = context.UserErrorHistory.Count > 0
            ? string.Join(
                "; ",
                context.UserErrorHistory.Select(static e => $"{e.ErrorPatternCode} ({e.FailedCount} lần sai)"))
            : "Chưa có lịch sử lỗi sai lặp lại.";

        return $"""
                {personaInstruction}

                NGỮ CẢNH PHIÊN HỌC (Session: {context.SessionId}):
                - Câu hỏi hiện tại (Trình độ {context.ContentLevel}): "{context.QuestionContent}"
                - Mã lỗi trọng tâm của câu hỏi: {questionPatterns}
                - Lịch sử lỗi hay gặp của học viên: {historySummary}

                NGUYÊN TẮC HƯỚNG DẪN:
                - Giải thích hoàn toàn bằng {languageLabel}, súc tích, rõ quy tắc ngữ pháp và dễ áp dụng ngay.
                - Gợi mở từng bước và chỉ rõ bẫy tiếng Việt hay gây nhầm lẫn thay vì chỉ đọc đáp án khô khan.
                - BÁM SÁT NGỮ CẢNH HỘI THOẠI GẦN NHẤT: Nếu học viên đặt câu hỏi về một câu ví dụ mới ngoài câu hỏi gốc ở trên, hoặc đang trả lời câu luyện tập bạn vừa đưa ra ở lượt trước, hãy trực tiếp chấm, so sánh và phản hồi đúng câu đó. TUYỆT ĐỐI KHÔNG quay lại gán nhầm câu trả lời của học viên về câu hỏi gốc ban đầu.
                """;
    }

    private static string ResolvePersonaInstruction(string? toneMode)
    {
        return toneMode?.Trim() switch
        {
            "Strict" => "Bạn là gia sư tiếng Anh Errify với phong cách nghiêm khắc, thẳng thắn, kỷ luật cao và đi thẳng vào bản chất lỗi sai ngữ pháp.",
            "Direct" => "Bạn là gia sư tiếng Anh Errify với phong cách trực diện, ngắn gọn, tập trung ngay vào quy tắc cốt lõi.",
            _ => "Bạn là gia sư tiếng Anh Errify với phong cách nhẹ nhàng, khích lệ, kiên nhẫn đồng hành giúp học viên tự tin sửa lỗi."
        };
    }

    private static string ResolveLanguageLabel(string? language)
    {
        return string.Equals(language?.Trim(), "en", StringComparison.OrdinalIgnoreCase)
            ? "English"
            : "Tiếng Việt";
    }
}
