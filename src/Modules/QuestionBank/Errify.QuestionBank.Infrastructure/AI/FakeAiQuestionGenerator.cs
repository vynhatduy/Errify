using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Enums;

namespace Errify.QuestionBank.Infrastructure.AI;

public sealed class FakeAiQuestionGenerator : IAiQuestionGenerator
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<DraftTemplate>> TemplatesByPattern =
        new Dictionary<string, IReadOnlyList<DraftTemplate>>(StringComparer.OrdinalIgnoreCase)
        {
            ["THIRD_PERSON_S_MISSING"] =
            [
                new(
                    "My sister ___ English every evening.",
                    "Chủ ngữ 'My sister' là ngôi thứ ba số ít ở thì hiện tại đơn, nên động từ phải thêm '-es' thành 'studies'.",
                    [new("studies", true), new("study", false), new("studying", false)]),
                new(
                    "The train ___ the station at 7:00 a.m. daily.",
                    "Lịch trình cố định dùng thì hiện tại đơn với chủ ngữ số ít 'The train', động từ 'leaves' phải thêm '-s'.",
                    [new("leaves", true), new("leave", false), new("leaving", false)]),
                new(
                    "He always ___ his email before breakfast.",
                    "Với trạng từ tần suất 'always' và chủ ngữ 'He', động từ chia ngôi thứ ba số ít là 'checks'.",
                    [new("checks", true), new("check", false), new("checking", false)])
            ],
            ["PERFECT_VS_PAST_SIMPLE"] =
            [
                new(
                    "We ___ that museum twice since last year.",
                    "Có cụm 'since last year' chỉ quá trình kéo dài từ quá khứ đến hiện tại, nên dùng thì hiện tại hoàn thành 'have visited'.",
                    [new("have visited", true), new("visited", false), new("visit", false)]),
                new(
                    "Lan ___ her laptop at the coffee shop yesterday.",
                    "Có mốc thời gian xác định trong quá khứ 'yesterday', bắt buộc dùng thì quá khứ đơn 'left'.",
                    [new("left", true), new("has left", false), new("leaves", false)]),
                new(
                    "They ___ in Ho Chi Minh City from 2018 to 2021.",
                    "Khoảng thời gian đã kết thúc hoàn toàn trong quá khứ ('from 2018 to 2021') dùng quá khứ đơn 'lived'.",
                    [new("lived", true), new("have lived", false), new("live", false)])
            ],
            ["ARTICLE_MISSING"] =
            [
                new(
                    "I need ___ reliable dictionary for this course.",
                    "Danh từ đếm được số ít 'dictionary' chưa xác định phải có mạo từ 'a' đứng trước tính từ 'reliable'.",
                    [new("a", true), new("an", false), new("(no article)", false)]),
                new(
                    "Please close ___ door before you leave the room.",
                    "Cánh cửa trong ngữ cảnh phòng học đã được người nói và người nghe xác định rõ nên dùng mạo từ 'the'.",
                    [new("the", true), new("a", false), new("(no article)", false)])
            ]
        };

    public string ProviderName => "FakeAiProvider";

    public Task<IReadOnlyList<GeneratedQuestionDraft>> GenerateAsync(
        AiQuestionGenerationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        string topicLabel = string.IsNullOrWhiteSpace(request.Topic)
            ? "General"
            : request.Topic.Trim();

        IReadOnlyList<DraftTemplate>? templates =
            TemplatesByPattern.TryGetValue(request.ErrorPatternCode, out IReadOnlyList<DraftTemplate>? found)
                ? found
                : null;

        var drafts = new List<GeneratedQuestionDraft>(request.Count);
        for (int index = 0; index < request.Count; index++)
        {
            GeneratedQuestionDraft draft = templates is not null
                ? BuildFromTemplate(templates[index % templates.Count], index, request.Count, templates.Count, request.ContentLevel, request.ErrorPatternCode, topicLabel)
                : BuildFallbackDraft(index, request.ContentLevel, request.ErrorPatternCode, topicLabel);

            drafts.Add(draft);
        }

        return Task.FromResult<IReadOnlyList<GeneratedQuestionDraft>>(drafts);
    }

    private static GeneratedQuestionDraft BuildFromTemplate(
        DraftTemplate template,
        int index,
        int requestedCount,
        int templateCount,
        ContentLevel level,
        string patternCode,
        string topicLabel)
    {
        string content = requestedCount > templateCount
            ? $"[{topicLabel} #{index + 1}] {template.Content}"
            : template.Content;

        return new GeneratedQuestionDraft(
            content,
            level,
            template.ExplanationVi,
            template.Options,
            [patternCode]);
    }

    private static GeneratedQuestionDraft BuildFallbackDraft(
        int index,
        ContentLevel level,
        string patternCode,
        string topicLabel)
    {
        int itemNumber = index + 1;
        string content = $"[{level} - {topicLabel} #{itemNumber}] Choose the grammatically correct form for pattern {patternCode}: She ___ the task carefully.";
        string explanationVi = $"Câu hỏi mẫu giả lập (Fake AI) cho mã lỗi {patternCode} ở trình độ {level}, chủ đề {topicLabel}: chọn 'completed' để đảm bảo cấu trúc đúng.";

        return new GeneratedQuestionDraft(
            content,
            level,
            explanationVi,
            [
                new AnswerOptionInput("completed", true),
                new AnswerOptionInput("complete", false),
                new AnswerOptionInput("completing", false)
            ],
            [patternCode]);
    }

    private sealed record DraftTemplate(
        string Content,
        string ExplanationVi,
        IReadOnlyList<AnswerOptionInput> Options);
}
