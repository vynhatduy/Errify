namespace Errify.ErrorAnalysis.Contracts;

public sealed record UserTopErrorContract(
    string ErrorPatternCode,
    int FailedCount,
    DateTimeOffset LastFailedAtUtc);

public interface IErrorAnalysisGateway
{
    Task<IReadOnlyList<UserTopErrorContract>> GetTopErrorsAsync(
        Guid userId,
        int topN,
        CancellationToken cancellationToken = default);
}
