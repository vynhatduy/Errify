namespace Errify.ErrorAnalysis.Application.Abstractions;

public interface IErrorAnalysisUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
