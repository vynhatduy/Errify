using Errify.UserProfile.Application.Abstractions;

namespace Errify.UserProfile.Infrastructure.Persistence;

public sealed class UserProfileUnitOfWork : IUserProfileUnitOfWork
{
    private readonly UserProfileDbContext _dbContext;

    public UserProfileUnitOfWork(UserProfileDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return _dbContext.SaveChangesAsync(cancellationToken);
    }
}
