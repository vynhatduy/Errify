using Errify.ErrorAnalysis.Application.Abstractions;
using Errify.ErrorAnalysis.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Errify.ErrorAnalysis.Infrastructure.Persistence;

public sealed class UserErrorRecordRepository : IUserErrorRecordRepository
{
    private readonly ErrorAnalysisDbContext _dbContext;

    public UserErrorRecordRepository(ErrorAnalysisDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<UserErrorRecord?> FindByUserAndPatternAsync(
        Guid userId,
        string errorPatternCode,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.UserErrorRecords
            .FirstOrDefaultAsync(
                r => r.UserId == userId && r.ErrorPatternCode == errorPatternCode,
                cancellationToken);
    }

    public async Task AddAsync(UserErrorRecord record, CancellationToken cancellationToken = default)
    {
        await _dbContext.UserErrorRecords.AddAsync(record, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<UserErrorRecord>> GetByUserOrderedByFrequencyAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.UserErrorRecords
            .AsNoTracking()
            .Where(r => r.UserId == userId)
            .OrderByDescending(static r => r.FailedCount)
            .ThenByDescending(static r => r.LastFailedAtUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
