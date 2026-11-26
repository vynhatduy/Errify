namespace Errify.SharedKernel.Outbox;

public interface IInboxStore
{
    Task<bool> TryClaimAsync(InboxMessage message, CancellationToken cancellationToken = default);

    Task MarkProcessedAsync(
        Guid messageId,
        string handlerName,
        DateTimeOffset processedOnUtc,
        CancellationToken cancellationToken = default);

    Task ReleaseClaimAsync(
        Guid messageId,
        string handlerName,
        CancellationToken cancellationToken = default);
}
