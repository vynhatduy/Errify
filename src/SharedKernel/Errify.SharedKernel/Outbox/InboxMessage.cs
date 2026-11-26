namespace Errify.SharedKernel.Outbox;

public sealed class InboxMessage
{
    private InboxMessage()
    {
    }

    public InboxMessage(Guid id, string type, string content, DateTimeOffset occurredOnUtc)
        : this(id, id, string.Empty, type, content, occurredOnUtc)
    {
    }

    public InboxMessage(
        Guid id,
        Guid messageId,
        string handlerName,
        string type,
        string content,
        DateTimeOffset occurredOnUtc)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Inbox row Id cannot be empty.", nameof(id));
        }

        if (messageId == Guid.Empty)
        {
            throw new ArgumentException("Inbox MessageId cannot be empty.", nameof(messageId));
        }

        ArgumentNullException.ThrowIfNull(handlerName);
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        Id = id;
        MessageId = messageId;
        HandlerName = handlerName;
        Type = type;
        Content = content;
        OccurredOnUtc = occurredOnUtc;
    }

    public Guid Id { get; private set; }

    public Guid MessageId { get; private set; }

    public string HandlerName { get; private set; } = string.Empty;

    public string Type { get; private set; } = string.Empty;

    public string Content { get; private set; } = string.Empty;

    public DateTimeOffset OccurredOnUtc { get; private set; }

    public DateTimeOffset? ProcessedOnUtc { get; private set; }

    public string? Error { get; private set; }

    public void MarkProcessed(DateTimeOffset processedOnUtc)
    {
        ProcessedOnUtc = processedOnUtc;
        Error = null;
    }

    public void MarkFailed(string error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        Error = error;
    }
}
