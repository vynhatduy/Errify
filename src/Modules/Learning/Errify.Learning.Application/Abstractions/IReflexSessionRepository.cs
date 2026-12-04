using Errify.Learning.Domain.Entities;

namespace Errify.Learning.Application.Abstractions;

public interface IReflexSessionRepository
{
    Task AddAsync(ReflexSession session, CancellationToken cancellationToken = default);

    Task<ReflexSession?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
}
