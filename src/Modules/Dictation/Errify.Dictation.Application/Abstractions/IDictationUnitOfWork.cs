namespace Errify.Dictation.Application.Abstractions;

public interface IDictationUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
