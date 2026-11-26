using Errify.AdaptiveLearning.Domain.Entities;
using Errify.AdaptiveLearning.Domain.Enums;
using Errify.QuestionBank.Contracts;

namespace Errify.AdaptiveLearning.Application.Models;

public sealed record DailyReviewOptionDto(
    Guid OptionId,
    string Text,
    int DisplayOrder);

public sealed record DailyReviewItemDto(
    Guid ItemId,
    int OrderIndex,
    string ErrorPatternCode,
    Guid QuestionId,
    string Content,
    string ContentLevel,
    IReadOnlyList<DailyReviewOptionDto> Options);

public sealed record DailyReviewQueueDto(
    Guid QueueId,
    Guid UserId,
    DateOnly Date,
    DailyReviewQueueStatus Status,
    int TotalItems,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<DailyReviewItemDto> Items);

internal static class DailyReviewMappings
{
    public static DailyReviewQueueDto ToDto(
        this DailyReviewQueue queue,
        IReadOnlyDictionary<Guid, QuestionPromptContract> promptsById)
    {
        List<DailyReviewItemDto> items = queue.Items
            .OrderBy(static i => i.OrderIndex)
            .Select(item =>
            {
                promptsById.TryGetValue(item.QuestionId, out QuestionPromptContract? prompt);

                List<DailyReviewOptionDto> options = prompt is null
                    ? []
                    : prompt.Options
                        .OrderBy(static o => o.DisplayOrder)
                        .Select(static o => new DailyReviewOptionDto(o.OptionId, o.Text, o.DisplayOrder))
                        .ToList();

                return new DailyReviewItemDto(
                    item.Id,
                    item.OrderIndex,
                    item.ErrorPatternCode,
                    item.QuestionId,
                    prompt?.Content ?? string.Empty,
                    prompt?.ContentLevel ?? string.Empty,
                    options);
            })
            .ToList();

        return new DailyReviewQueueDto(
            queue.Id,
            queue.UserId,
            queue.Date,
            queue.Status,
            items.Count,
            queue.CreatedAtUtc,
            items);
    }
}
