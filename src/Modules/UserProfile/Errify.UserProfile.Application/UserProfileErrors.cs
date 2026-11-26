using Errify.SharedKernel.Results;

namespace Errify.UserProfile.Application;

public static class UserProfileErrors
{
    public static readonly Error NotFound = new(
        "UserProfile.NotFound",
        "User profile was not found.");
}
