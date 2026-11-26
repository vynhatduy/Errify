using Errify.SharedKernel.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Errify.Api.Infrastructure.Outbox;

public sealed class EfCoreInboxStore : IInboxStore
{
    private readonly IOutboxDbContext _dbContext;

    public EfCoreInboxStore(IOutboxDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<bool> TryClaimAsync(InboxMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        _dbContext.InboxMessages.Add(message);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateException)
        {
            if (_dbContext is DbContext efContext)
            {
                efContext.Entry(message).State = EntityState.Detached;
            }

            bool alreadyExists = await _dbContext.InboxMessages
                .AsNoTracking()
                .AnyAsync(
                    m => m.MessageId == message.MessageId && m.HandlerName == message.HandlerName,
                    cancellationToken)
                .ConfigureAwait(false);

            if (alreadyExists)
            {
                return false;
            }

            throw;
        }
    }

    public async Task MarkProcessedAsync(
        Guid messageId,
        string handlerName,
        DateTimeOffset processedOnUtc,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(handlerName);

        InboxMessage? claimed = await _dbContext.InboxMessages
            .SingleOrDefaultAsync(
                m => m.MessageId == messageId && m.HandlerName == handlerName,
                cancellationToken)
            .ConfigureAwait(false);

        if (claimed is null)
        {
            return;
        }

        claimed.MarkProcessed(processedOnUtc);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task ReleaseClaimAsync(
        Guid messageId,
        string handlerName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(handlerName);

        if (_dbContext is DbContext efContext)
        {
            foreach (var entry in efContext.ChangeTracker.Entries<InboxMessage>()
                         .Where(e => e.Entity.MessageId == messageId && e.Entity.HandlerName == handlerName)
                         .ToList())
            {
                entry.State = EntityState.Detached;
            }
        }

        await _dbContext.InboxMessages
            .Where(m => m.MessageId == messageId && m.HandlerName == handlerName)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
