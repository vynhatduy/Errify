using Errify.SharedKernel.Domain;

namespace Errify.AIIntegration.Domain.Entities;

public sealed class TutorMessage : Entity
{
    private TutorMessage()
    {
    }

    internal TutorMessage(
        Guid id,
        Guid conversationId,
        string role,
        string content,
        DateTimeOffset createdAtUtc)
        : base(id)
    {
        ConversationId = conversationId;
        Role = role;
        Content = content;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid ConversationId { get; private set; }

    public string Role { get; private set; } = "user";

    public string Content { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; private set; }
}
