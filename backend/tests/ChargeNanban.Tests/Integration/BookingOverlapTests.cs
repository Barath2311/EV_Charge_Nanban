using System.Security.Claims;
using ChargeNanban.Api.Configuration;
using ChargeNanban.Api.Controllers;
using ChargeNanban.Api.Data;
using ChargeNanban.Api.DTOs;
using ChargeNanban.Api.Entities;
using ChargeNanban.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ChargeNanban.Tests.Integration;

/// <summary>
/// Real PostgreSQL + PostGIS integration tests verifying the database-level
/// `no_overlapping_bookings` EXCLUDE USING gist constraint.
/// Run against your local Docker PostGIS DB:
///   dotnet test backend/ChargeNanban.slnx --filter "FullyQualifiedName~BookingOverlapTests"
/// Uses isolated temporary rows and cleans them up in finally blocks.
/// </summary>
public class BookingOverlapTests
{
    private static string? GetConnectionString()
    {
        DotEnvLoader.LoadIfExists(Directory.GetCurrentDirectory());
        return Environment.GetEnvironmentVariable("CHARGENANBAN_TEST_DB")
            ?? Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
    }

    private static AppDbContext CreatePostgresDb(string connectionString) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.UseNetTopologySuite())
            .Options);

    private static BookingsController CreateController(AppDbContext db, Guid driverId)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim("sub", driverId.ToString()),
            new Claim("role", UserRoles.Driver)
        ], "TestAuth");

        return new BookingsController(db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };
    }

    private static async Task<bool> CanConnectAsync(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return false;
        }

        try
        {
            await using var db = CreatePostgresDb(connectionString);
            return await db.Database.CanConnectAsync();
        }
        catch
        {
            return false;
        }
    }

    private static async Task<(User Driver1, User Driver2, User Owner, HostListing Listing)> SeedAsync(
        AppDbContext db)
    {
        var suffix = Guid.NewGuid().ToString("N");
        var d1 = new User { FullName = "D1", Email = $"it-d1-{suffix}@test.local", PasswordHash = "h", Role = UserRoles.Driver };
        var d2 = new User { FullName = "D2", Email = $"it-d2-{suffix}@test.local", PasswordHash = "h", Role = UserRoles.Driver };
        var owner = new User { FullName = "H1", Email = $"it-h1-{suffix}@test.local", PasswordHash = "h", Role = UserRoles.Host };
        var listing = new HostListing
        {
            OwnerId = owner.Id,
            Title = $"IT Charger {suffix[..6]}",
            HostType = HostTypes.Hotel,
            AddressLine = "Integration Test St",
            City = "Chennai",
            Location = GeoPointHelper.FromLatLon(13.0827, 80.2707),
            ChargerKw = 11m,
            PlugType = PlugTypes.Type2,
            PricePerKwh = 15m,
            Is24Hours = true,
            IsActive = true,
            VerificationStatus = VerificationStatuses.Verified
        };

        db.Users.AddRange(d1, d2, owner);
        db.HostListings.Add(listing);
        await db.SaveChangesAsync();
        return (d1, d2, owner, listing);
    }

    private static async Task CleanupAsync(string connectionString, Guid listingId, params Guid[] userIds)
    {
        await using var db = CreatePostgresDb(connectionString);
        await db.Bookings.Where(b => b.HostListingId == listingId).ExecuteDeleteAsync();
        await db.HostListings.Where(h => h.Id == listingId).ExecuteDeleteAsync();
        await db.Users.Where(u => userIds.Contains(u.Id)).ExecuteDeleteAsync();
    }

    [Fact]
    public async Task PostgresExcludeConstraint_RejectsOverlap_AllowsBackToBack_AndFreesCancelledOrExpired()
    {
        var conn = GetConnectionString();
        if (!await CanConnectAsync(conn))
        {
            return; // Live PostgreSQL not available in this environment (e.g., offline CI/sandbox).
        }

        await using var setupDb = CreatePostgresDb(conn!);
        var (d1, d2, owner, listing) = await SeedAsync(setupDb);

        try
        {
            var baseTime = DateTimeOffset.UtcNow.AddHours(4);
            var c1 = CreateController(setupDb, d1.Id);
            await using var db2 = CreatePostgresDb(conn!);
            var c2 = CreateController(db2, d2.Id);

            // 1. First booking: [baseTime, baseTime + 1h) -> 201 Created
            var first = await c1.Create(
                new CreateBookingRequest(listing.Id, baseTime, baseTime.AddHours(1), 8m),
                CancellationToken.None);
            var firstBooking = Assert.IsType<BookingResponse>(Assert.IsType<CreatedAtActionResult>(first).Value);

            // 2. Overlapping booking: [baseTime + 30m, baseTime + 90m) -> 409 Conflict (SQLSTATE 23P01)
            var overlap = await c2.Create(
                new CreateBookingRequest(listing.Id, baseTime.AddMinutes(30), baseTime.AddMinutes(90), 8m),
                CancellationToken.None);
            Assert.IsType<ConflictObjectResult>(overlap);

            // 3. Back-to-back booking: [baseTime + 1h, baseTime + 2h) -> ALLOWED because range is half-open '[)'
            await using var db3 = CreatePostgresDb(conn!);
            var c3 = CreateController(db3, d2.Id);
            var adjacent = await c3.Create(
                new CreateBookingRequest(listing.Id, baseTime.AddHours(1), baseTime.AddHours(2), 8m),
                CancellationToken.None);
            Assert.IsType<CreatedAtActionResult>(adjacent);

            // 4. Cancel first booking -> slot becomes free -> new booking in exact same window SUCCEEDS
            Assert.IsType<OkObjectResult>(await c1.Cancel(firstBooking.Id, CancellationToken.None));

            await using var db4 = CreatePostgresDb(conn!);
            var c4 = CreateController(db4, d2.Id);
            var afterCancel = await c4.Create(
                new CreateBookingRequest(listing.Id, baseTime, baseTime.AddHours(1), 8m),
                CancellationToken.None);
            Assert.IsType<CreatedAtActionResult>(afterCancel);
        }
        finally
        {
            await CleanupAsync(conn!, listing.Id, d1.Id, d2.Id, owner.Id);
        }
    }

    [Fact]
    public async Task PostgresExcludeConstraint_ConcurrentRequests_AllowsExactlyOneWinner()
    {
        var conn = GetConnectionString();
        if (!await CanConnectAsync(conn))
        {
            return;
        }

        await using var setupDb = CreatePostgresDb(conn!);
        var (d1, d2, owner, listing) = await SeedAsync(setupDb);

        try
        {
            var start = DateTimeOffset.UtcNow.AddHours(8);
            var end = start.AddHours(1);

            var task1 = Task.Run(async () =>
            {
                await using var db = CreatePostgresDb(conn!);
                var controller = CreateController(db, d1.Id);
                return await controller.Create(new CreateBookingRequest(listing.Id, start, end, 10m), CancellationToken.None);
            });

            var task2 = Task.Run(async () =>
            {
                await using var db = CreatePostgresDb(conn!);
                var controller = CreateController(db, d2.Id);
                return await controller.Create(new CreateBookingRequest(listing.Id, start, end, 10m), CancellationToken.None);
            });

            var results = await Task.WhenAll(task1, task2);
            Assert.Single(results, r => r is CreatedAtActionResult);
            Assert.Single(results, r => r is ConflictObjectResult);
        }
        finally
        {
            await CleanupAsync(conn!, listing.Id, d1.Id, d2.Id, owner.Id);
        }
    }
}
