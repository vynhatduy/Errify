namespace Errify.Identity.Application.Abstractions;

public interface ISessionValidationService
{
    Task<bool> IsSessionActiveAsync(Guid sessionId, CancellationToken cancellationToken = default);

    void InvalidateSession(Guid sessionId);

    void InvalidateSessions(IEnumerable<Guid> sessionIds);
}
