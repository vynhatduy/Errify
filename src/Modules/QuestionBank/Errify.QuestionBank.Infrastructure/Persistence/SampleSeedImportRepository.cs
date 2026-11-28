using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Errify.QuestionBank.Infrastructure.Persistence;

public sealed class SampleSeedImportRepository : ISampleSeedImportRepository
{
    private readonly QuestionBankDbContext _dbContext;

    public SampleSeedImportRepository(QuestionBankDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<SampleSeedImport?> GetBySeedKeyAsync(string seedKey, CancellationToken cancellationToken = default)
    {
        return _dbContext.SampleSeedImports
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.SeedKey == seedKey, cancellationToken);
    }

    public async Task<bool> TryInsertMarkerAsync(SampleSeedImport marker, CancellationToken cancellationToken = default)
    {
        await _dbContext.SampleSeedImports.AddAsync(marker, cancellationToken).ConfigureAwait(false);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            _dbContext.Entry(marker).State = EntityState.Detached;
            return false;
        }
    }

    public async Task UpdateCountAsync(Guid markerId, int questionCount, CancellationToken cancellationToken = default)
    {
        SampleSeedImport? marker = await _dbContext.SampleSeedImports
            .FirstOrDefaultAsync(x => x.Id == markerId, cancellationToken)
            .ConfigureAwait(false);

        if (marker is null)
        {
            return;
        }

        marker.Complete(questionCount);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException ex)
    {
        if (ex.InnerException is PostgresException pgEx && pgEx.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return true;
        }

        string message = ex.InnerException?.Message ?? ex.Message;
        return message.Contains("UNIQUE constraint failed", StringComparison.OrdinalIgnoreCase)
            || message.Contains("duplicate key value violates unique constraint", StringComparison.OrdinalIgnoreCase);
    }
}
