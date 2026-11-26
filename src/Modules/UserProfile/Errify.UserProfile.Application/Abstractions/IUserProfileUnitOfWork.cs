namespace Errify.UserProfile.Application.Abstractions;

public interface IUserProfileUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
