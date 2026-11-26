using System.Text.Json;
using Errify.AdaptiveLearning.Application.Abstractions;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Errify.AdaptiveLearning.Infrastructure.Persistence;

public sealed class AdaptiveLearningUnitOfWork : IAdaptiveLearningUnitOfWork
{
    private readonly AdaptiveLearningDbContext _dbContext;
    private readonly TimeProvider _timeProvider;

    public AdaptiveLearningUnitOfWork(AdaptiveLearningDbContext dbContext, TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider;
    }

    public void EnqueueIntegrationEvent(IIntegrationEvent integrationEvent)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        Type eventType = integrationEvent.GetType();
        string typeName = eventType.AssemblyQualifiedName ?? eventType.FullName ?? eventType.Name;
        string content = JsonSerializer.Serialize(integrationEvent, eventType);

        var outboxMessage = new OutboxMessage(
            integrationEvent.EventId,
            typeName,
            content,
            _timeProvider.GetUtcNow());

        _dbContext.OutboxMessages.Add(outboxMessage);
    }

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyConflictException(
                "A concurrency conflict occurred while saving daily review queue changes.",
                ex);
        }
    }
}
