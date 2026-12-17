using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.AIIntegration.Domain.Entities;

public sealed class TutorConversation : AggregateRoot
{
    private readonly List<TutorMessage> _messages = [];

    private TutorConversation()
    {
    }

    private TutorConversation(
        Guid id,
        Guid userId,
        string title,
        string mode,
        Guid? sessionId,
        Guid? questionId,
        DateTimeOffset now)
        : base(id)
    {
        UserId = userId;
        Title = title;
        Mode = mode;
        SessionId = sessionId;
        QuestionId = questionId;
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
    }

    public Guid UserId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Mode { get; private set; } = "General";

    public Guid? SessionId { get; private set; }

    public Guid? QuestionId { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public IReadOnlyCollection<TutorMessage> Messages => _messages.AsReadOnly();

    public static TutorConversation Create(
        Guid id,
        Guid userId,
        string? title,
        string? mode,
        Guid? sessionId,
        Guid? questionId,
        DateTimeOffset now)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("Tutor.InvalidConversationId", "Conversation Id cannot be empty.");
        }

        if (userId == Guid.Empty)
        {
            throw new DomainException("Tutor.InvalidUserId", "User Id cannot be empty.");
        }

        string normalizedTitle = string.IsNullOrWhiteSpace(title)
            ? "Cuộc trò chuyện cùng Gia sư AI"
            : title.Trim();
        if (normalizedTitle.Length > 200)
        {
            normalizedTitle = normalizedTitle[..200];
        }

        string normalizedMode = string.IsNullOrWhiteSpace(mode) ? "General" : mode.Trim();
        if (normalizedMode.Length > 32)
        {
            normalizedMode = normalizedMode[..32];
        }

        return new TutorConversation(id, userId, normalizedTitle, normalizedMode, sessionId, questionId, now);
    }

    public TutorMessage AppendMessage(string role, string content, DateTimeOffset now)
    {
        string normalizedRole = string.Equals(role, "assistant", StringComparison.OrdinalIgnoreCase)
            ? "assistant"
            : "user";

        string normalizedContent = (content ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(normalizedContent))
        {
            throw new DomainException("Tutor.EmptyMessage", "Message content cannot be empty.");
        }

        var message = new TutorMessage(Guid.NewGuid(), Id, normalizedRole, normalizedContent, now);
        _messages.Add(message);
        UpdatedAtUtc = now;

        if (_messages.Count == 1 && normalizedRole == "user" && Title == "Cuộc trò chuyện cùng Gia sư AI")
        {
            Title = normalizedContent.Length > 80
                ? normalizedContent[..77].TrimEnd() + "..."
                : normalizedContent;
        }

        return message;
    }
}
