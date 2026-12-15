using Errify.Identity.Domain.Entities;

namespace Errify.Identity.Application.Abstractions;

public interface IIdentityRepository
{
    Task<bool> ExistsByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default);

    Task<bool> AnyAdminExistsAsync(CancellationToken cancellationToken = default);

    Task<int> CountAdminsAsync(CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<User> Users, int TotalCount, int AdminCount, int VerifiedCount, int LockedOutCount)> ListUsersForAdminAsync(
        string? search,
        DateTimeOffset nowUtc,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<User> Users, int TotalCount, int FilteredCount, int AdminCount, int VerifiedCount, int LockedOutCount)> SearchUsersForAdminAsync(
        string? search,
        string? role,
        bool? isEmailVerified,
        bool? isLockedOut,
        string? sortBy,
        string? sortDir,
        DateTimeOffset nowUtc,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<User?> FindByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default);

    Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<User>> SearchUsersDirectoryAsync(
        string search,
        int take,
        CancellationToken cancellationToken = default);

    Task AddUserAsync(User user, CancellationToken cancellationToken = default);

    void RemoveUser(User user);

    Task AddEmailVerificationTokenAsync(EmailVerificationToken token, CancellationToken cancellationToken = default);

    Task<EmailVerificationToken?> FindEmailVerificationTokenAsync(
        Guid userId,
        string tokenHash,
        CancellationToken cancellationToken = default);

    Task<DateTimeOffset?> GetLatestVerificationTokenCreatedAtAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task InvalidateUnusedEmailVerificationTokensAsync(
        Guid userId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default) => Task.CompletedTask;

    Task<IdentityAuthSettings?> GetAuthSettingsAsync(CancellationToken cancellationToken = default);

    Task UpsertAuthSettingsAsync(IdentityAuthSettings settings, CancellationToken cancellationToken = default);

    Task AddRefreshTokenAsync(RefreshToken refreshToken, CancellationToken cancellationToken = default);

    Task<RefreshToken?> FindRefreshTokenByHashAsync(string tokenHash, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RefreshToken>> GetActiveRefreshTokensByFamilyAsync(
        Guid tokenFamilyId,
        CancellationToken cancellationToken = default);

    Task AddPasswordResetTokenAsync(PasswordResetToken token, CancellationToken cancellationToken = default);

    Task<PasswordResetToken?> FindPasswordResetTokenByHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default);

    Task<DateTimeOffset?> GetLatestPasswordResetTokenCreatedAtAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task InvalidateUnusedPasswordResetTokensAsync(
        Guid userId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);

    Task RevokeAllUserRefreshTokensAsync(
        Guid userId,
        DateTimeOffset nowUtc,
        string reason,
        CancellationToken cancellationToken = default);

    Task AddUserSessionAsync(UserSession session, CancellationToken cancellationToken = default) => Task.CompletedTask;

    Task<UserSession?> FindUserSessionByIdAsync(Guid sessionId, CancellationToken cancellationToken = default) =>
        Task.FromResult<UserSession?>(null);

    Task<IReadOnlyList<UserSession>> GetUserSessionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<UserSession>>([]);

    Task<IReadOnlyList<Guid>> GetActiveUserSessionIdsAsync(
        Guid userId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    Task<IReadOnlyList<Guid>> RevokeOtherUserSessionsAsync(
        Guid userId,
        Guid excludeSessionId,
        DateTimeOffset nowUtc,
        string reason,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    Task<IReadOnlyList<Guid>> RevokeAllUserSessionsAsync(
        Guid userId,
        DateTimeOffset nowUtc,
        string reason,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    Task<bool> IsUserSessionActiveAsync(
        Guid sessionId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    Task<int> PurgeOldSessionsAsync(
        DateTimeOffset cutoffUtc,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(0);
}
