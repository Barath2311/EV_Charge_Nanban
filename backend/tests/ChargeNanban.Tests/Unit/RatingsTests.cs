using System.Security.Claims;
using ChargeNanban.Api.Controllers;
using ChargeNanban.Api.Data;
using ChargeNanban.Api.DTOs;
using ChargeNanban.Api.Entities;
using ChargeNanban.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ChargeNanban.Tests.Unit;

public class RatingsTests
{
    private static AppDbContext CreateInMemoryDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options);

    private static RatingsController CreateController(AppDbContext db, Guid userId, string role = UserRoles.Driver)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim("sub", userId.ToString()),
            new Claim("role", role)
        ], "TestAuth");

        return new RatingsController(db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };
    }

    private static async Task<(User Driver, HostListing Listing, Booking Booking)> SeedBookingAsync(
        AppDbContext db,
        string status,
        HostListing? existingListing = null)
    {
        var driver = new User
        {
            FullName = "Driver",
            Email = $"dr-{Guid.NewGuid():N}@t.local",
            PasswordHash = "h",
            Role = UserRoles.Driver
        };

        var listing = existingListing;
        if (listing is null)
        {
            var owner = new User
            {
                FullName = "Host",
                Email = $"hs-{Guid.NewGuid():N}@t.local",
                PasswordHash = "h",
                Role = UserRoles.Host
            };
            listing = new HostListing
            {
                OwnerId = owner.Id,
                Title = "Stay Charger",
                HostType = HostTypes.Hotel,
                AddressLine = "Main St",
                City = "Chennai",
                Location = GeoPointHelper.FromLatLon(13.08, 80.27),
                ChargerKw = 11m,
                PlugType = PlugTypes.Type2,
                PricePerKwh = 15m,
                Is24Hours = true,
                IsActive = true,
                VerificationStatus = VerificationStatuses.Verified
            };
            db.Users.Add(owner);
            db.HostListings.Add(listing);
        }

        var start = DateTimeOffset.UtcNow.AddHours(-2);
        var booking = new Booking
        {
            DriverId = driver.Id,
            HostListingId = listing.Id,
            StartTime = start,
            EndTime = start.AddHours(1),
            Status = status,
            PricePerKwhSnapshot = 15m,
            EstimatedKwh = 10m,
            EstimatedCost = 150m
        };

        db.Users.Add(driver);
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        return (driver, listing, booking);
    }

    [Fact]
    public async Task Create_BlocksNonCompletedBooking_AndBlocksOtherDriver()
    {
        await using var db = CreateInMemoryDb();
        var (driver, _, confirmedBooking) = await SeedBookingAsync(db, BookingStatuses.Confirmed);

        var ownerController = CreateController(db, driver.Id);
        Assert.IsType<BadRequestObjectResult>(
            await ownerController.Create(new CreateRatingRequest(confirmedBooking.Id, 5, "Great"), CancellationToken.None));

        var (_, _, completedBooking) = await SeedBookingAsync(db, BookingStatuses.Completed);
        var otherController = CreateController(db, Guid.NewGuid());
        var forbidden = Assert.IsType<ObjectResult>(
            await otherController.Create(new CreateRatingRequest(completedBooking.Id, 5, "Fake"), CancellationToken.None));
        Assert.Equal(StatusCodes.Status403Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Create_UpdatesHostAverage_AndPreventsDuplicateRatingPerBooking()
    {
        await using var db = CreateInMemoryDb();
        var (d1, listing, b1) = await SeedBookingAsync(db, BookingStatuses.Completed);
        var (d2, _, b2) = await SeedBookingAsync(db, BookingStatuses.Completed, listing);

        var c1 = CreateController(db, d1.Id);
        var c2 = CreateController(db, d2.Id);

        var r1 = Assert.IsType<ObjectResult>(
            await c1.Create(new CreateRatingRequest(b1.Id, 5, "Smooth experience"), CancellationToken.None));
        Assert.Equal(StatusCodes.Status201Created, r1.StatusCode);

        // Duplicate rating on same booking rejected with 409 Conflict.
        Assert.IsType<ConflictObjectResult>(
            await c1.Create(new CreateRatingRequest(b1.Id, 1, "Changed my mind"), CancellationToken.None));

        Assert.IsType<ObjectResult>(
            await c2.Create(new CreateRatingRequest(b2.Id, 3, "Decent"), CancellationToken.None));

        var updatedListing = await db.HostListings.SingleAsync(h => h.Id == listing.Id);
        Assert.Equal(2, updatedListing.RatingCount);
        Assert.Equal(4.00m, updatedListing.AvgRating);
    }
}
