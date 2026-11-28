using Errify.QuestionBank.Domain.Entities;

namespace Errify.QuestionBank.Application.Abstractions;

public interface ISampleSeedImportRepository
{
    Task<SampleSeedImport?> GetBySeedKeyAsync(string seedKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Attempts to insert and flush the one-time seed marker. Returns false if another request already inserted it.
    /// </summary>
    Task<bool> TryInsertMarkerAsync(SampleSeedImport marker, CancellationToken cancellationToken = default);

    Task UpdateCountAsync(Guid markerId, int questionCount, CancellationToken cancellationToken = default);
}
