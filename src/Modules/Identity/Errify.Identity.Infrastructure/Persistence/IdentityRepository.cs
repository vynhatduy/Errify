using Errify.Identity.Application.Abstractions;
using Errify.Identity.Domain;
using Errify.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Errify.Identity.Infrastructure.Persistence;

public sealed class IdentityRepository : IIdentityRepository
{
    private readonly IdentityDbContext _dbContext;

    public IdentityRepository(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<bool> ExistsByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        return _dbContext.Users
            .AsNoTracking()
            .AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);
    }

    public Task<bool> AnyAdminExistsAsync(CancellationToken cancellationToken = default)
    {
        return _dbContext.Users
            .AsNoTracking()
            .AnyAsync(u => u.Role == UserRoles.Admin, cancellationToken);
    }

    public Task<int> CountAdminsAsync(CancellationToken cancellationToken = default)
    {
        return _dbContext.Users
            .AsNoTracking()
            .CountAsync(u => u.Role == UserRoles.Admin, cancellationToken);
    }

    public async Task<(IReadOnlyList<User> Users, int TotalCount, int AdminCount, int VerifiedCount, int LockedOutCount)> ListUsersForAdminAsync(
        string? search,
        DateTimeOffset nowUtc,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        (IReadOnlyList<User> users, int totalCount, _, int adminCount, int verifiedCount, int lockedOutCount) =
            await SearchUsersForAdminAsync(search, null, null, null, null, null, nowUtc, skip, take, cancellationToken)
                .ConfigureAwait(false);

        return (users, totalCount, adminCount, verifiedCount, lockedOutCount);
    }

    public async Task<(IReadOnlyList<User> Users, int TotalCount, int FilteredCount, int AdminCount, int VerifiedCount, int LockedOutCount)> SearchUsersForAdminAsync(
        string? search,
        string? role,
        bool? isEmailVerified,
        bool? isLockedOut,
        string? sortBy,
        string? sortDir,
        DateTimeOffset nowUtc,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        IQueryable<User> baseQuery = _dbContext.Users.AsNoTracking();

        int totalCount = await baseQuery.CountAsync(cancellationToken).ConfigureAwait(false);
        int adminCount = await baseQuery.CountAsync(u => u.Role == UserRoles.Admin, cancellationToken).ConfigureAwait(false);
        int verifiedCount = await baseQuery.CountAsync(u => u.IsEmailVerified, cancellationToken).ConfigureAwait(false);
        int lockedOutCount = await baseQuery.CountAsync(u => u.LockoutEndUtc != null && u.LockoutEndUtc > nowUtc, cancellationToken).ConfigureAwait(false);

        IQueryable<User> filtered = baseQuery;
        if (!string.IsNullOrWhiteSpace(search))
        {
            string normalizedSearch = search.Trim().ToUpperInvariant();
            filtered = filtered.Where(u => u.NormalizedEmail.Contains(normalizedSearch));
        }

        if (!string.IsNullOrWhiteSpace(role))
        {
            string trimmedRole = role.Trim();
            filtered = filtered.Where(u => u.Role == trimmedRole);
        }

        if (isEmailVerified.HasValue)
        {
            bool verified = isEmailVerified.Value;
            filtered = filtered.Where(u => u.IsEmailVerified == verified);
        }

        if (isLockedOut.HasValue)
        {
            filtered = isLockedOut.Value
                ? filtered.Where(u => u.LockoutEndUtc != null && u.LockoutEndUtc > nowUtc)
                : filtered.Where(u => u.LockoutEndUtc == null || u.LockoutEndUtc <= nowUtc);
        }

        int filteredCount = await filtered.CountAsync(cancellationToken).ConfigureAwait(false);

        bool ascending = string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase);
        IOrderedQueryable<User> ordered = (sortBy?.Trim().ToLowerInvariant()) switch
        {
            "email" => ascending
                ? filtered.OrderBy(static u => u.NormalizedEmail).ThenBy(static u => u.Id)
                : filtered.OrderByDescending(static u => u.NormalizedEmail).ThenBy(static u => u.Id),
            "role" => ascending
                ? filtered.OrderBy(static u => u.Role).ThenByDescending(static u => u.CreatedAtUtc)
                : filtered.OrderByDescending(static u => u.Role).ThenByDescending(static u => u.CreatedAtUtc),
            "verified" => ascending
                ? filtered.OrderBy(static u => u.IsEmailVerified).ThenByDescending(static u => u.CreatedAtUtc)
                : filtered.OrderByDescending(static u => u.IsEmailVerified).ThenByDescending(static u => u.CreatedAtUtc),
            "locked" => ascending
                ? filtered.OrderBy(u => u.LockoutEndUtc != null && u.LockoutEndUtc > nowUtc).ThenByDescending(static u => u.CreatedAtUtc)
                : filtered.OrderByDescending(u => u.LockoutEndUtc != null && u.LockoutEndUtc > nowUtc).ThenByDescending(static u => u.CreatedAtUtc),
            _ => ascending
                ? filtered.OrderBy(static u => u.CreatedAtUtc).ThenBy(static u => u.Id)
                : filtered.OrderByDescending(static u => u.CreatedAtUtc).ThenBy(static u => u.Id)
        };

        List<User> users = await ordered
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return (users, totalCount, filteredCount, adminCount, verifiedCount, lockedOutCount);
    }

    public Task<User?> FindByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        return _dbContext.Users
            .SingleOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);
    }

    public Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return _dbContext.Users
            .SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
    }

    public async Task<IReadOnlyList<User>> SearchUsersDirectoryAsync(
        string search,
        int take,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return [];
        }

        string trimmedSearch = search.Trim();
        string normalizedSearch = trimmedSearch.ToUpperInvariant();
        int clampedTake = Math.Clamp(take, 1, 20);

        return await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.DisplayName != null && u.DisplayName.ToUpper().Contains(normalizedSearch))
            .OrderByDescending(static u => u.CreatedAtUtc)
            .ThenBy(static u => u.Id)
            .Take(clampedTake)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public Task AddUserAsync(User user, CancellationToken cancellationToken = default)
    {
        _dbContext.Users.Add(user);
        return Task.CompletedTask;
    }

    public void RemoveUser(User user)
    {
        _dbContext.Users.Remove(user);
    }

    public Task AddEmailVerificationTokenAsync(EmailVerificationToken token, CancellationToken cancellationToken = default)
    {
        _dbContext.EmailVerificationTokens.Add(token);
        return Task.CompletedTask;
    }

    public Task<EmailVerificationToken?> FindEmailVerificationTokenAsync(
        Guid userId,
        string tokenHash,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.EmailVerificationTokens
            .SingleOrDefaultAsync(t => t.UserId == userId && t.TokenHash == tokenHash, cancellationToken);
    }

    public async Task<DateTimeOffset?> GetLatestVerificationTokenCreatedAtAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.EmailVerificationTokens
            .AsNoTracking()
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAtUtc)
            .Select(t => (DateTimeOffset?)t.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task InvalidateUnusedEmailVerificationTokensAsync(
        Guid userId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        List<EmailVerificationToken> activeTokens = await _dbContext.EmailVerificationTokens
            .Where(t => t.UserId == userId && t.UsedAtUtc == null && t.ExpiresAtUtc > nowUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (EmailVerificationToken token in activeTokens)
        {
            token.MarkUsed(nowUtc);
        }
    }

    public Task<IdentityAuthSettings?> GetAuthSettingsAsync(CancellationToken cancellationToken = default)
    {
        return _dbContext.AuthSettings
            .SingleOrDefaultAsync(s => s.Id == IdentityAuthSettings.SingletonId, cancellationToken);
    }

    public async Task UpsertAuthSettingsAsync(IdentityAuthSettings settings, CancellationToken cancellationToken = default)
    {
        bool exists = await _dbContext.AuthSettings
            .AnyAsync(s => s.Id == settings.Id, cancellationToken)
            .ConfigureAwait(false);

        if (!exists)
        {
            _dbContext.AuthSettings.Add(settings);
        }
    }

    public Task AddRefreshTokenAsync(RefreshToken refreshToken, CancellationToken cancellationToken = default)
    {
        _dbContext.RefreshTokens.Add(refreshToken);
        return Task.CompletedTask;
    }

    public Task<RefreshToken?> FindRefreshTokenByHashAsync(string tokenHash, CancellationToken cancellationToken = default)
    {
        return _dbContext.RefreshTokens
            .SingleOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);
    }

    public async Task<IReadOnlyList<RefreshToken>> GetActiveRefreshTokensByFamilyAsync(
        Guid tokenFamilyId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.RefreshTokens
            .Where(t => t.TokenFamilyId == tokenFamilyId && t.RevokedAtUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public Task AddPasswordResetTokenAsync(PasswordResetToken token, CancellationToken cancellationToken = default)
    {
        _dbContext.PasswordResetTokens.Add(token);
        return Task.CompletedTask;
    }

    public Task<PasswordResetToken?> FindPasswordResetTokenByHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.PasswordResetTokens
            .SingleOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);
    }

    public async Task<DateTimeOffset?> GetLatestPasswordResetTokenCreatedAtAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.PasswordResetTokens
            .AsNoTracking()
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAtUtc)
            .Select(t => (DateTimeOffset?)t.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task InvalidateUnusedPasswordResetTokensAsync(
        Guid userId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        List<PasswordResetToken> unused = await _dbContext.PasswordResetTokens
            .Where(t => t.UserId == userId && t.UsedAtUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (PasswordResetToken token in unused)
        {
            token.MarkUsed(nowUtc);
        }
    }

    public async Task RevokeAllUserRefreshTokensAsync(
        Guid userId,
        DateTimeOffset nowUtc,
        string reason,
        CancellationToken cancellationToken = default)
    {
        List<RefreshToken> active = await _dbContext.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAtUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (RefreshToken token in active)
        {
            token.Revoke(nowUtc, reason);
        }
    }

    public Task AddUserSessionAsync(UserSession session, CancellationToken cancellationToken = default)
    {
        _dbContext.UserSessions.Add(session);
        return Task.CompletedTask;
    }

    public Task<UserSession?> FindUserSessionByIdAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        return _dbContext.UserSessions
            .SingleOrDefaultAsync(s => s.Id == sessionId, cancellationToken);
    }

    public async Task<IReadOnlyList<UserSession>> GetUserSessionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.UserSessions
            .AsNoTracking()
            .Where(s => s.UserId == userId)
            .OrderByDescending(static s => s.LastSeenAtUtc)
            .Take(100)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Guid>> GetActiveUserSessionIdsAsync(
        Guid userId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.UserSessions
            .AsNoTracking()
            .Where(s => s.UserId == userId && s.RevokedAtUtc == null && s.ExpiresAtUtc > nowUtc)
            .Select(static s => s.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Guid>> RevokeOtherUserSessionsAsync(
        Guid userId,
        Guid excludeSessionId,
        DateTimeOffset nowUtc,
        string reason,
        CancellationToken cancellationToken = default)
    {
        List<UserSession> otherSessions = await _dbContext.UserSessions
            .Where(s => s.UserId == userId && s.Id != excludeSessionId && s.RevokedAtUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        List<RefreshToken> otherTokens = await _dbContext.RefreshTokens
            .Where(t => t.UserId == userId && t.TokenFamilyId != excludeSessionId && t.RevokedAtUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var revokedIds = new HashSet<Guid>();
        foreach (UserSession session in otherSessions)
        {
            session.Revoke(nowUtc, reason);
            revokedIds.Add(session.Id);
        }

        foreach (RefreshToken token in otherTokens)
        {
            token.Revoke(nowUtc, reason);
            revokedIds.Add(token.TokenFamilyId);
        }

        return revokedIds.ToArray();
    }

    public async Task<IReadOnlyList<Guid>> RevokeAllUserSessionsAsync(
        Guid userId,
        DateTimeOffset nowUtc,
        string reason,
        CancellationToken cancellationToken = default)
    {
        List<UserSession> activeSessions = await _dbContext.UserSessions
            .Where(s => s.UserId == userId && s.RevokedAtUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var revokedIds = new List<Guid>(activeSessions.Count);
        foreach (UserSession session in activeSessions)
        {
            session.Revoke(nowUtc, reason);
            revokedIds.Add(session.Id);
        }

        return revokedIds;
    }

    public async Task<bool> IsUserSessionActiveAsync(
        Guid sessionId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.UserSessions
            .AsNoTracking()
            .AnyAsync(
                s => s.Id == sessionId && s.RevokedAtUtc == null && s.ExpiresAtUtc > nowUtc,
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<int> PurgeOldSessionsAsync(
        DateTimeOffset cutoffUtc,
        CancellationToken cancellationToken = default)
    {
        int removedSessions = await _dbContext.UserSessions
            .Where(s => (s.RevokedAtUtc != null && s.RevokedAtUtc < cutoffUtc) || s.ExpiresAtUtc < cutoffUtc)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        await _dbContext.RefreshTokens
            .Where(t => (t.RevokedAtUtc != null && t.RevokedAtUtc < cutoffUtc) || t.ExpiresAtUtc < cutoffUtc)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        return removedSessions;
    }
}
