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

        List<User> users = await filtered
            .OrderByDescending(static u => u.CreatedAtUtc)
            .ThenBy(static u => u.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return (users, totalCount, adminCount, verifiedCount, lockedOutCount);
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

    public Task AddUserAsync(User user, CancellationToken cancellationToken = default)
    {
        _dbContext.Users.Add(user);
        return Task.CompletedTask;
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
}
