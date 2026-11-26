namespace Errify.AdaptiveLearning.Application.Abstractions;

public interface IAdaptiveLearningUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
