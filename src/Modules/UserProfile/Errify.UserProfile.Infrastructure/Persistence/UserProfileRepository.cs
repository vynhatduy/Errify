using Errify.UserProfile.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using UserProfileEntity = Errify.UserProfile.Domain.Entities.UserProfile;

namespace Errify.UserProfile.Infrastructure.Persistence;

public sealed class UserProfileRepository : IUserProfileRepository
{
    private readonly UserProfileDbContext _dbContext;

    public UserProfileRepository(UserProfileDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<UserProfileEntity?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return _dbContext.UserProfiles.SingleOrDefaultAsync(p => p.Id == userId, cancellationToken);
    }

    public Task AddAsync(UserProfileEntity profile, CancellationToken cancellationToken = default)
    {
        _dbContext.UserProfiles.Add(profile);
        return Task.CompletedTask;
    }
}
