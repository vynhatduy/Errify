using Errify.Learning.Domain.Entities;

namespace Errify.Learning.Application.Abstractions;

public interface ILearningSessionRepository
{
    Task AddAsync(LearningSession session, CancellationToken cancellationToken = default);

    Task<LearningSession?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<LearningSession?> GetByIdReadOnlyAsync(Guid id, CancellationToken cancellationToken = default);
}
