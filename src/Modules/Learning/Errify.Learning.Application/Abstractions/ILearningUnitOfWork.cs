using Errify.SharedKernel.Outbox;

namespace Errify.Learning.Application.Abstractions;

public interface ILearningUnitOfWork
{
    void EnqueueIntegrationEvent(IIntegrationEvent integrationEvent);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
