namespace Errify.Identity.Domain;

public static class UserRoles
{
    public const string Learner = "Learner";
    public const string Admin = "Admin";

    public static bool IsValid(string? role)
    {
        return string.Equals(role, Learner, StringComparison.Ordinal)
            || string.Equals(role, Admin, StringComparison.Ordinal);
    }
}
