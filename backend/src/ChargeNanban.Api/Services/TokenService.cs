using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ChargeNanban.Api.Configuration;
using ChargeNanban.Api.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace ChargeNanban.Api.Services;

public class TokenService(IOptions<JwtOptions> options, IHostEnvironment environment)
{
    private readonly JwtOptions _options = options.Value;

    public (string Token, DateTimeOffset ExpiresAt) CreateAccessToken(User user)
    {
        var keyBytes = Encoding.UTF8.GetBytes(_options.Key);
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(keyBytes),
            SecurityAlgorithms.HmacSha256);

        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(_options.ExpiryMinutes);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim("name", user.FullName),
            new Claim("role", user.Role),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }

    public void WriteAuthCookie(HttpResponse response, string token, DateTimeOffset expiresAt)
    {
        response.Cookies.Append(_options.CookieName, token, BuildCookieOptions(expiresAt));
    }

    public void ClearAuthCookie(HttpResponse response)
    {
        response.Cookies.Delete(_options.CookieName, BuildCookieOptions(null));
    }

    private CookieOptions BuildCookieOptions(DateTimeOffset? expiresAt) => new()
    {
        HttpOnly = true,
        Secure = !environment.IsDevelopment(), // HTTPS-only outside local HTTP development
        SameSite = SameSiteMode.Lax,
        Path = "/",
        Expires = expiresAt
    };
}
