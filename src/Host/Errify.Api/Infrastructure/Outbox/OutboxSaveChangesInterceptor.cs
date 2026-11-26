using System.Runtime.CompilerServices;
using System.Text.Json;
using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Errify.Api.Infrastructure.Outbox;

public sealed class OutboxSaveChangesInterceptor : SaveChangesInterceptor
{
    private readonly ConditionalWeakTable<DbContext, PendingOutboxBatch> _pendingBatches = new();
    private readonly TimeProvider _timeProvider;

    public OutboxSaveChangesInterceptor(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        _timeProvider = timeProvider;
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        StageDomainEventsAsOutboxMessages(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        StageDomainEventsAsOutboxMessages(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        ClearTrackedDomainEvents(eventData.Context);
        return base.SavedChanges(eventData, result);
    }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        ClearTrackedDomainEvents(eventData.Context);
        return base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        DiscardStagedOutboxMessages(eventData.Context);
        base.SaveChangesFailed(eventData);
    }

    public override Task SaveChangesFailedAsync(
        DbContextErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
        DiscardStagedOutboxMessages(eventData.Context);
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    private void StageDomainEventsAsOutboxMessages(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        _pendingBatches.Remove(context);

        List<AggregateRoot> aggregates = context.ChangeTracker
            .Entries<AggregateRoot>()
            .Select(static entry => entry.Entity)
            .Where(static entity => entity.DomainEvents.Count > 0)
            .ToList();

        if (aggregates.Count == 0)
        {
            return;
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        var outboxMessages = new List<OutboxMessage>();

        foreach (AggregateRoot aggregate in aggregates)
        {
            foreach (DomainEvent domainEvent in aggregate.DomainEvents)
            {
                Type eventType = domainEvent.GetType();
                string typeName = eventType.AssemblyQualifiedName
                    ?? eventType.FullName
                    ?? eventType.Name;
                string payload = JsonSerializer.Serialize(domainEvent, eventType);

                outboxMessages.Add(new OutboxMessage(domainEvent.EventId, typeName, payload, now));
            }
        }

        context.Set<OutboxMessage>().AddRange(outboxMessages);
        _pendingBatches.Add(context, new PendingOutboxBatch(aggregates, outboxMessages));
    }

    private void ClearTrackedDomainEvents(DbContext? context)
    {
        if (context is null || !_pendingBatches.TryGetValue(context, out PendingOutboxBatch? batch))
        {
            return;
        }

        _pendingBatches.Remove(context);

        foreach (AggregateRoot aggregate in batch.Aggregates)
        {
            aggregate.ClearDomainEvents();
        }
    }

    private void DiscardStagedOutboxMessages(DbContext? context)
    {
        if (context is null || !_pendingBatches.TryGetValue(context, out PendingOutboxBatch? batch))
        {
            return;
        }

        _pendingBatches.Remove(context);

        foreach (OutboxMessage message in batch.OutboxMessages)
        {
            EntityEntry<OutboxMessage> entry = context.Entry(message);
            if (entry.State == EntityState.Added)
            {
                entry.State = EntityState.Detached;
            }
        }
    }

    private sealed record PendingOutboxBatch(
        List<AggregateRoot> Aggregates,
        List<OutboxMessage> OutboxMessages);
}
