using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Messaging;
using FluentAssertions;

namespace Errify.Tests.Unit.SharedKernel;

[Trait("Category", "Unit")]
public sealed class EntityAndAggregateRootTests
{
    [Fact]
    public void Entity_WithSameIdAndType_ShouldBeEqual()
    {
        var id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var first = new SampleEntity(id);
        var second = new SampleEntity(id);

        first.Equals(second).Should().BeTrue();
        (first == second).Should().BeTrue();
        (first != second).Should().BeFalse();
        first.GetHashCode().Should().Be(second.GetHashCode());
    }

    [Fact]
    public void Entity_WithDifferentIds_ShouldNotBeEqual()
    {
        var first = new SampleEntity(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"));
        var second = new SampleEntity(Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"));

        first.Equals(second).Should().BeFalse();
        (first == second).Should().BeFalse();
        (first != second).Should().BeTrue();
    }

    [Fact]
    public void Entity_OfDifferentTypesWithSameId_ShouldNotBeEqual()
    {
        var id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        Entity first = new SampleEntity(id);
        Entity second = new OtherEntity(id);

        first.Equals(second).Should().BeFalse();
        (first == second).Should().BeFalse();
    }

    [Fact]
    public void TransientEntities_WithEmptyId_ShouldOnlyEqualSameReference()
    {
        var first = new SampleEntity();
        var second = new SampleEntity();

        first.Equals(first).Should().BeTrue();
        first.Equals(second).Should().BeFalse();
        (first == second).Should().BeFalse();
        first.Equals(null).Should().BeFalse();
        (first == null).Should().BeFalse();
        (null == first).Should().BeFalse();
        ((SampleEntity?)null == null).Should().BeTrue();
    }

    [Fact]
    public void AggregateRoot_ShouldInheritEntityAndManageDomainEvents()
    {
        var id = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var timestamp = new DateTimeOffset(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);
        var aggregate = new SampleAggregate(id);
        var firstEvent = new SampleAggregateEvent(Guid.NewGuid(), timestamp, "first");
        var secondEvent = new SampleAggregateEvent(Guid.NewGuid(), timestamp, "second");

        aggregate.Should().BeAssignableTo<Entity>();

        aggregate.RecordChange(firstEvent);
        aggregate.RecordChange(secondEvent);

        aggregate.DomainEvents.Should().HaveCount(2);
        aggregate.DomainEvents.Should().ContainInOrder(firstEvent, secondEvent);
        aggregate.DomainEvents.Should().AllBeAssignableTo<INotification>();

        aggregate.ClearDomainEvents();

        aggregate.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void AggregateRoot_RaiseNullDomainEvent_ShouldThrowArgumentNullException()
    {
        var aggregate = new SampleAggregate(Guid.NewGuid());

        Action act = () => aggregate.RecordChange(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    private sealed class SampleEntity : Entity
    {
        public SampleEntity()
        {
        }

        public SampleEntity(Guid id)
            : base(id)
        {
        }
    }

    private sealed class OtherEntity : Entity
    {
        public OtherEntity(Guid id)
            : base(id)
        {
        }
    }

    private sealed class SampleAggregate : AggregateRoot
    {
        public SampleAggregate(Guid id)
            : base(id)
        {
        }

        public void RecordChange(DomainEvent domainEvent)
        {
            RaiseDomainEvent(domainEvent);
        }
    }

    private sealed record SampleAggregateEvent : DomainEvent
    {
        public SampleAggregateEvent(Guid eventId, DateTimeOffset occurredOnUtc, string action)
            : base(eventId, occurredOnUtc)
        {
            Action = action;
        }

        public string Action { get; }
    }
}
