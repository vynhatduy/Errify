using Errify.Identity.Domain.Entities;

namespace Errify.Identity.Application.Abstractions;

public interface ITokenService
{
    string GenerateAccessToken(User user, Guid? sessionId = null);

    string GenerateOpaqueToken();

    string HashToken(string rawToken);

    TimeSpan GetAccessTokenLifetime();

    TimeSpan GetRefreshTokenLifetime();
}
