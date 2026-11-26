using Errify.SharedKernel.Outbox;

namespace Errify.Identity.Application.Abstractions;

public interface IIdentityUnitOfWork
{
    void EnqueueIntegrationEvent(IIntegrationEvent integrationEvent);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
