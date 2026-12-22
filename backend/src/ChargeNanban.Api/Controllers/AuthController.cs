using ChargeNanban.Api.Data;
using ChargeNanban.Api.DTOs;
using ChargeNanban.Api.Entities;
using ChargeNanban.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ChargeNanban.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController(
    AppDbContext dbContext,
    IPasswordHasher<User> passwordHasher,
    TokenService tokenService) : ControllerBase
{
    [HttpPost("register")]
    public async Task<IActionResult> Register(
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var normalizedRole = request.Role.Trim().ToLowerInvariant();
        if (!UserRoles.PublicSignupRoles.Contains(normalizedRole))
        {
            return BadRequest(new
            {
                message = "Only 'driver' or 'host' roles can be registered publicly."
            });
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var emailExists = await dbContext.Users
            .AnyAsync(u => u.Email == normalizedEmail, cancellationToken);

        if (emailExists)
        {
            return Conflict(new
            {
                message = "An account with this email already exists."
            });
        }

        var now = DateTimeOffset.UtcNow;
        var user = new User
        {
            FullName = request.FullName.Trim(),
            Email = normalizedEmail,
            Role = normalizedRole,
            CreatedAt = now,
            UpdatedAt = now
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        dbContext.Users.Add(user);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Conflict(new
            {
                message = "An account with this email already exists."
            });
        }

        var (token, expiresAt) = tokenService.CreateAccessToken(user);
        tokenService.WriteAuthCookie(Response, token, expiresAt);

        return StatusCode(StatusCodes.Status201Created, UserResponse.FromEntity(user));
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await dbContext.Users
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail, cancellationToken);

        // Generic error prevents attackers from discovering whether an email is registered.
        const string invalidMessage = "Invalid email or password.";
        if (user is null)
        {
            return Unauthorized(new { message = invalidMessage });
        }

        var verificationResult = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verificationResult == PasswordVerificationResult.Failed)
        {
            return Unauthorized(new { message = invalidMessage });
        }

        if (verificationResult == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
            user.UpdatedAt = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var (token, expiresAt) = tokenService.CreateAccessToken(user);
        tokenService.WriteAuthCookie(Response, token, expiresAt);

        return Ok(UserResponse.FromEntity(user));
    }

    [HttpPost("logout")]
    public IActionResult Logout()
    {
        tokenService.ClearAuthCookie(Response);
        return Ok(new { message = "Logged out." });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (userId is null)
        {
            return Unauthorized(new { message = "Invalid authentication token." });
        }

        var user = await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId.Value, cancellationToken);

        if (user is null)
        {
            return Unauthorized(new { message = "Account not found." });
        }

        return Ok(UserResponse.FromEntity(user));
    }
}
