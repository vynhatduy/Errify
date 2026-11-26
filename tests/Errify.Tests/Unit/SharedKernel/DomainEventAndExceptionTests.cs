using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using FluentAssertions;

namespace Errify.Tests.Unit.SharedKernel;

[Trait("Category", "Unit")]
public sealed class DomainEventAndExceptionTests
{
    [Fact]
    public void DomainEvent_ShouldImplementINotificationAndPreserveDeterministicTimestamp()
    {
        var eventId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var occurredOnUtc = new DateTimeOffset(2026, 11, 26, 8, 30, 0, TimeSpan.Zero);
        var timeProvider = new FixedTimeProvider(occurredOnUtc);

        var domainEvent = new SampleDomainEvent(eventId, "payload", timeProvider);

        domainEvent.Should().BeAssignableTo<INotification>();
        domainEvent.EventId.Should().Be(eventId);
        domainEvent.OccurredOnUtc.Should().Be(occurredOnUtc);
        domainEvent.Payload.Should().Be("payload");
    }

    [Fact]
    public void DomainEvent_WithExplicitTimestamp_ShouldStoreEventIdAndTimestamp()
    {
        var eventId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var occurredOnUtc = new DateTimeOffset(2026, 11, 26, 9, 0, 0, TimeSpan.Zero);

        var domainEvent = new SampleTimestampEvent(eventId, occurredOnUtc);

        domainEvent.EventId.Should().Be(eventId);
        domainEvent.OccurredOnUtc.Should().Be(occurredOnUtc);
    }

    [Fact]
    public void DomainEvent_WithEmptyEventId_ShouldThrowArgumentException()
    {
        var timeProvider = new FixedTimeProvider(new DateTimeOffset(2026, 11, 26, 8, 30, 0, TimeSpan.Zero));

        Action act = () => _ = new SampleDomainEvent(Guid.Empty, "payload", timeProvider);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void DomainEvent_WithNullTimeProvider_ShouldThrowArgumentNullException()
    {
        Action act = () => _ = new SampleDomainEvent(Guid.NewGuid(), "payload", null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void DomainException_ShouldExposeErrorAndStableErrorCode()
    {
        var error = new Error("Question.TooManyBlanks", "Question cannot contain more than 2 blanks.");

        var exception = new DomainException(error);

        exception.Should().BeAssignableTo<Exception>();
        exception.Error.Should().Be(error);
        exception.ErrorCode.Should().Be("Question.TooManyBlanks");
        exception.Message.Should().Be("Question cannot contain more than 2 blanks.");
    }

    [Fact]
    public void DomainException_WithErrorNone_ShouldThrowArgumentException()
    {
        Action act = () => _ = new DomainException(Error.None);

        act.Should().Throw<ArgumentException>();
    }

    private sealed record SampleDomainEvent : DomainEvent
    {
        public SampleDomainEvent(Guid eventId, string payload, TimeProvider timeProvider)
            : base(eventId, timeProvider)
        {
            Payload = payload;
        }

        public string Payload { get; }
    }

    private sealed record SampleTimestampEvent : DomainEvent
    {
        public SampleTimestampEvent(Guid eventId, DateTimeOffset occurredOnUtc)
            : base(eventId, occurredOnUtc)
        {
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
