namespace ChargeNanban.Api.Entities;

public static class UserRoles
{
    public const string Driver = "driver";
    public const string Host = "host";
    public const string Admin = "admin";

    public static readonly string[] PublicSignupRoles = [Driver, Host];
    public static readonly string[] All = [Driver, Host, Admin];
}

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = UserRoles.Driver;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
