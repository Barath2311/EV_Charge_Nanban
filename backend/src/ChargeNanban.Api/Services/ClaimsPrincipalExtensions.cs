using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace ChargeNanban.Api.Services;

public static class ClaimsPrincipalExtensions
{
    public static Guid? GetUserId(this ClaimsPrincipal user)
    {
        var rawId = user.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? user.FindFirstValue(ClaimTypes.NameIdentifier);

        return Guid.TryParse(rawId, out var userId) ? userId : null;
    }

    public static string? GetUserRole(this ClaimsPrincipal user) =>
        user.FindFirstValue("role") ?? user.FindFirstValue(ClaimTypes.Role);
}
