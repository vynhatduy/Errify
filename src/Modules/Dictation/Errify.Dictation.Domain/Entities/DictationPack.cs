using Errify.SharedKernel.Domain;

namespace Errify.Dictation.Domain.Entities;

public sealed class DictationPack : AggregateRoot
{
    private readonly List<DictationItem> _items = [];

    private DictationPack()
    {
    }

    private DictationPack(
        Guid id,
        string title,
        string? description,
        string contentLevel,
        bool isPublished,
        Guid createdByUserId,
        DateTimeOffset createdAtUtc)
        : base(id)
    {
        Title = title;
        Description = description;
        ContentLevel = contentLevel;
        IsPublished = isPublished;
        CreatedByUserId = createdByUserId;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = createdAtUtc;
    }

    public string Title { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public string ContentLevel { get; private set; } = "B1";

    public bool IsPublished { get; private set; }

    public Guid CreatedByUserId { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public IReadOnlyCollection<DictationItem> Items => _items.AsReadOnly();

    public static DictationPack Create(
        string title,
        string? description,
        string contentLevel,
        Guid createdByUserId,
        DateTimeOffset nowUtc,
        bool isPublished = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        string normalizedLevel = string.IsNullOrWhiteSpace(contentLevel)
            ? "B1"
            : contentLevel.Trim().ToUpperInvariant();

        return new DictationPack(
            Guid.NewGuid(),
            title.Trim(),
            string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            normalizedLevel,
            isPublished,
            createdByUserId,
            nowUtc);
    }

    public DictationItem AddItem(
        int orderIndex,
        string title,
        string transcript,
        string audioFileName,
        string audioStorageKey,
        string contentType,
        long audioSizeBytes)
    {
        var item = DictationItem.Create(
            Id,
            orderIndex,
            title,
            transcript,
            audioFileName,
            audioStorageKey,
            contentType,
            audioSizeBytes);

        _items.Add(item);
        return item;
    }

    public void SetPublished(bool isPublished, DateTimeOffset nowUtc)
    {
        IsPublished = isPublished;
        UpdatedAtUtc = nowUtc;
    }
}
