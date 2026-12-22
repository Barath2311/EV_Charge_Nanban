using System.IdentityModel.Tokens.Jwt;
using System.Text;
using ChargeNanban.Api.Configuration;
using ChargeNanban.Api.Controllers;
using ChargeNanban.Api.Data;
using ChargeNanban.Api.DTOs;
using ChargeNanban.Api.Entities;
using ChargeNanban.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace ChargeNanban.Tests.Unit;

public class AuthTests
{
    private const string TestJwtKey = "test-only-super-secret-jwt-key-32+chars!";

    private sealed class FakeHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "ChargeNanban.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static JwtOptions CreateJwtOptions() => new()
    {
        Issuer = "ChargeNanban",
        Audience = "ChargeNanban.Web",
        Key = TestJwtKey,
        ExpiryMinutes = 60,
        CookieName = JwtOptions.DefaultCookieName
    };

    private static AppDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        return new AppDbContext(options);
    }

    private static AuthController CreateController(
        AppDbContext dbContext,
        string environmentName = "Development")
    {
        var tokenService = new TokenService(
            Options.Create(CreateJwtOptions()),
            new FakeHostEnvironment(environmentName));

        var controller = new AuthController(
            dbContext,
            new PasswordHasher<User>(),
            tokenService)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };

        return controller;
    }

    [Fact]
    public void TokenService_CreatesValidJwtWithExpectedClaims()
    {
        var service = new TokenService(
            Options.Create(CreateJwtOptions()),
            new FakeHostEnvironment("Production"));

        var user = new User
        {
            Id = Guid.NewGuid(),
            FullName = "Arjun Kumar",
            Email = "arjun@example.com",
            Role = UserRoles.Host
        };

        var (token, expiresAt) = service.CreateAccessToken(user);
        Assert.True(expiresAt > DateTimeOffset.UtcNow);

        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var principal = handler.ValidateToken(token, new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = "ChargeNanban",
            ValidateAudience = true,
            ValidAudience = "ChargeNanban.Web",
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestJwtKey)),
            ValidateLifetime = true,
            NameClaimType = "name",
            RoleClaimType = "role"
        }, out _);

        Assert.Equal(user.Id, principal.GetUserId());
        Assert.Equal(UserRoles.Host, principal.GetUserRole());
        Assert.Equal("arjun@example.com", principal.FindFirst(JwtRegisteredClaimNames.Email)?.Value);
    }

    [Theory]
    [InlineData("admin")]
    [InlineData("ADMIN")]
    [InlineData("superadmin")]
    public async Task Register_RejectsNonPublicRoles(string role)
    {
        await using var db = CreateInMemoryDb();
        var controller = CreateController(db);

        var result = await controller.Register(
            new RegisterRequest("Hacker", "hack@example.com", "StrongPass123!", role),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(db.Users);
    }

    [Fact]
    public async Task Register_HashesPassword_SetsHttpOnlyCookie_AndPreventsDuplicateEmail()
    {
        await using var db = CreateInMemoryDb();
        var controller = CreateController(db);

        var firstResult = await controller.Register(
            new RegisterRequest("Divya Nair", "Divya@Example.com", "StrongPass123!", "driver"),
            CancellationToken.None);

        var created = Assert.IsType<ObjectResult>(firstResult);
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);

        var dto = Assert.IsType<UserResponse>(created.Value);
        Assert.Equal("divya@example.com", dto.Email);
        Assert.Equal(UserRoles.Driver, dto.Role);

        var savedUser = await db.Users.SingleAsync();
        Assert.NotEqual("StrongPass123!", savedUser.PasswordHash);

        var setCookie = controller.Response.Headers.SetCookie.ToString();
        Assert.Contains(JwtOptions.DefaultCookieName, setCookie);
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);

        var duplicateResult = await controller.Register(
            new RegisterRequest("Divya Again", "divya@example.com", "AnotherPass123!", "host"),
            CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(duplicateResult);
    }

    [Fact]
    public async Task Login_SucceedsForValidCredentials_AndReturnsGenericErrorForInvalid()
    {
        await using var db = CreateInMemoryDb();
        var controller = CreateController(db);

        await controller.Register(
            new RegisterRequest("Priya Raj", "priya@example.com", "CorrectPass123!", "host"),
            CancellationToken.None);

        controller.HttpContext.Response.Headers.Clear();
        var success = await controller.Login(
            new LoginRequest("PRIYA@example.com", "CorrectPass123!"),
            CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(success);
        var user = Assert.IsType<UserResponse>(okResult.Value);
        Assert.Equal("host", user.Role);
        Assert.Contains(JwtOptions.DefaultCookieName, controller.Response.Headers.SetCookie.ToString());

        controller.HttpContext.Response.Headers.Clear();
        var wrongPassword = await controller.Login(
            new LoginRequest("priya@example.com", "WrongPass999!"),
            CancellationToken.None);

        controller.HttpContext.Response.Headers.Clear();
        var unknownEmail = await controller.Login(
            new LoginRequest("nobody@example.com", "WrongPass999!"),
            CancellationToken.None);

        var wrongPwResult = Assert.IsType<UnauthorizedObjectResult>(wrongPassword);
        var unknownResult = Assert.IsType<UnauthorizedObjectResult>(unknownEmail);
        Assert.Equal(
            wrongPwResult.Value?.ToString(),
            unknownResult.Value?.ToString());
    }
}
