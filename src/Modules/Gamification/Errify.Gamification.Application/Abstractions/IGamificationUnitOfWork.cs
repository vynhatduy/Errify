namespace Errify.Gamification.Application.Abstractions;

public interface IGamificationUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
