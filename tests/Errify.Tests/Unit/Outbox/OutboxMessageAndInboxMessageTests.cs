using Errify.SharedKernel.Outbox;
using FluentAssertions;

namespace Errify.Tests.Unit.Outbox;

[Trait("Category", "Unit")]
public sealed class OutboxMessageAndInboxMessageTests
{
    [Fact]
    public void OutboxMessage_ShouldInitializeAndTransitionStateCleanly()
    {
        var id = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var occurredOnUtc = new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);
        var processedOnUtc = new DateTimeOffset(2026, 11, 26, 12, 0, 5, TimeSpan.Zero);

        var message = new OutboxMessage(id, "Errify.SampleEvent", "{\"value\":1}", occurredOnUtc);

        message.Id.Should().Be(id);
        message.Type.Should().Be("Errify.SampleEvent");
        message.Content.Should().Be("{\"value\":1}");
        message.OccurredOnUtc.Should().Be(occurredOnUtc);
        message.ProcessedOnUtc.Should().BeNull();
        message.Error.Should().BeNull();
        message.RetryCount.Should().Be(0);

        message.MarkFailed("Temporary failure");
        message.Error.Should().Be("Temporary failure");
        message.ProcessedOnUtc.Should().BeNull();
        message.RetryCount.Should().Be(1);

        message.MarkFailed("Second failure");
        message.Error.Should().Be("Second failure");
        message.RetryCount.Should().Be(2);

        message.MarkProcessed(processedOnUtc);
        message.ProcessedOnUtc.Should().Be(processedOnUtc);
        message.Error.Should().BeNull();
        message.RetryCount.Should().Be(2);
    }

    [Fact]
    public void OutboxMessage_WithInvalidArguments_ShouldThrowArgumentException()
    {
        var occurredOnUtc = new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);

        Action emptyIdAct = () => _ = new OutboxMessage(Guid.Empty, "Type", "{}", occurredOnUtc);
        Action emptyTypeAct = () => _ = new OutboxMessage(Guid.NewGuid(), "  ", "{}", occurredOnUtc);
        Action emptyContentAct = () => _ = new OutboxMessage(Guid.NewGuid(), "Type", "  ", occurredOnUtc);

        emptyIdAct.Should().Throw<ArgumentException>();
        emptyTypeAct.Should().Throw<ArgumentException>();
        emptyContentAct.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void InboxMessage_ShouldInitializeAndMarkProcessedCleanly()
    {
        var id = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var messageId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var occurredOnUtc = new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);
        var processedOnUtc = new DateTimeOffset(2026, 11, 26, 12, 0, 2, TimeSpan.Zero);

        var inbox = new InboxMessage(id, messageId, "TestHandler", "Errify.SampleEvent", "{\"value\":1}", occurredOnUtc);

        inbox.Id.Should().Be(id);
        inbox.MessageId.Should().Be(messageId);
        inbox.HandlerName.Should().Be("TestHandler");
        inbox.Type.Should().Be("Errify.SampleEvent");
        inbox.Content.Should().Be("{\"value\":1}");
        inbox.OccurredOnUtc.Should().Be(occurredOnUtc);
        inbox.ProcessedOnUtc.Should().BeNull();
        inbox.Error.Should().BeNull();

        inbox.MarkProcessed(processedOnUtc);

        inbox.ProcessedOnUtc.Should().Be(processedOnUtc);
        inbox.Error.Should().BeNull();
    }
}
