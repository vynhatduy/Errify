using Errify.ErrorAnalysis.Contracts;
using Errify.ErrorAnalysis.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Errify.ErrorAnalysis.Infrastructure.Contracts;

public sealed class ErrorAnalysisGateway : IErrorAnalysisGateway
{
    private readonly ErrorAnalysisDbContext _dbContext;

    public ErrorAnalysisGateway(ErrorAnalysisDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<UserTopErrorContract>> GetTopErrorsAsync(
        Guid userId,
        int topN,
        CancellationToken cancellationToken = default)
    {
        if (topN <= 0)
        {
            return [];
        }

        return await _dbContext.UserErrorRecords
            .AsNoTracking()
            .Where(r => r.UserId == userId)
            .OrderByDescending(static r => r.FailedCount)
            .ThenByDescending(static r => r.LastFailedAtUtc)
            .Take(topN)
            .Select(static r => new UserTopErrorContract(
                r.ErrorPatternCode,
                r.FailedCount,
                r.LastFailedAtUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
