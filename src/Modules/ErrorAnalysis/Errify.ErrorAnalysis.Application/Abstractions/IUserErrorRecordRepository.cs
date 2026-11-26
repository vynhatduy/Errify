using Errify.ErrorAnalysis.Domain.Entities;

namespace Errify.ErrorAnalysis.Application.Abstractions;

public interface IUserErrorRecordRepository
{
    Task<UserErrorRecord?> FindByUserAndPatternAsync(
        Guid userId,
        string errorPatternCode,
        CancellationToken cancellationToken = default);

    Task AddAsync(UserErrorRecord record, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UserErrorRecord>> GetByUserOrderedByFrequencyAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
