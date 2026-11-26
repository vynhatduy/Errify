using Errify.SharedKernel.Outbox;

namespace Errify.AdaptiveLearning.Application.Abstractions;

public interface IAdaptiveLearningUnitOfWork
{
    void EnqueueIntegrationEvent(IIntegrationEvent integrationEvent);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
