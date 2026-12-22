using System.ComponentModel.DataAnnotations;
using ChargeNanban.Api.Entities;

namespace ChargeNanban.Api.DTOs;

public record RegisterRequest(
    [Required, StringLength(100, MinimumLength = 2)] string FullName,
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(128, MinimumLength = 8)] string Password,
    [Required] string Role);

public record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public record UserResponse(
    Guid Id,
    string FullName,
    string Email,
    string Role,
    DateTimeOffset CreatedAt)
{
    public static UserResponse FromEntity(User user) =>
        new(user.Id, user.FullName, user.Email, user.Role, user.CreatedAt);
}
