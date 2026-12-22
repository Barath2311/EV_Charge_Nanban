using ChargeNanban.Api.Configuration;
using ChargeNanban.Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ChargeNanban.Api.Data;

/// <summary>
/// Seeds the initial Admin account strictly from environment variables / user secrets.
/// Public registration never allows creating an Admin.
/// </summary>
public static class AdminSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken = default)
    {
        using var scope = serviceProvider.CreateScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("AdminSeeder");
        var options = scope.ServiceProvider.GetRequiredService<IOptions<AdminSeedOptions>>().Value;

        if (string.IsNullOrWhiteSpace(options.Email) || string.IsNullOrWhiteSpace(options.Password))
        {
            logger.LogInformation("AdminSeed email/password not configured; skipping admin seed.");
            return;
        }

        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        try
        {
            if (!await dbContext.Database.CanConnectAsync(cancellationToken))
            {
                logger.LogWarning("Database unreachable; skipping admin seed.");
                return;
            }

            var normalizedEmail = options.Email.Trim().ToLowerInvariant();
            var exists = await dbContext.Users
                .AnyAsync(u => u.Email == normalizedEmail, cancellationToken);

            if (exists)
            {
                return;
            }

            var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
            var now = DateTimeOffset.UtcNow;
            var admin = new User
            {
                FullName = string.IsNullOrWhiteSpace(options.FullName)
                    ? "ChargeNanban Admin"
                    : options.FullName.Trim(),
                Email = normalizedEmail,
                Role = UserRoles.Admin,
                CreatedAt = now,
                UpdatedAt = now
            };
            admin.PasswordHash = passwordHasher.HashPassword(admin, options.Password);

            dbContext.Users.Add(admin);
            await dbContext.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Seeded initial admin user ({Email}).", normalizedEmail);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Admin seed could not run yet. Apply EF migrations first.");
        }
    }
}
