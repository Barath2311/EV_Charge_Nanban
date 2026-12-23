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

public class BookingRulesTests
{
    private static AppDbContext CreateInMemoryDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options);

    private static BookingsController CreateController(AppDbContext db, Guid userId, string role)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim("sub", userId.ToString()),
            new Claim("role", role)
        ], "TestAuth");

        return new BookingsController(db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };
    }

    private static async Task<(User Driver, User HostOwner, HostListing Listing)> SeedAsync(
        AppDbContext db,
        bool is24Hours = true,
        TimeOnly? openTime = null,
        TimeOnly? closeTime = null,
        decimal price = 15m,
        string hostType = HostTypes.Home)
    {
        var driver = new User
        {
            FullName = "Driver One",
            Email = $"driver-{Guid.NewGuid():N}@example.com",
            PasswordHash = "hash",
            Role = UserRoles.Driver
        };
        var owner = new User
        {
            FullName = "Host One",
            Email = $"host-{Guid.NewGuid():N}@example.com",
            PasswordHash = "hash",
            Role = UserRoles.Host
        };
        var listing = new HostListing
        {
            OwnerId = owner.Id,
            Owner = owner,
            Title = "Home Charger",
            HostType = hostType,
            AddressLine = "42 Secret Lane",
            City = "Chennai",
            Location = GeoPointHelper.FromLatLon(13.0827, 80.2707),
            ChargerKw = 7.4m,
            PlugType = PlugTypes.Type2,
            PricePerKwh = price,
            Is24Hours = is24Hours,
            OpenTime = openTime,
            CloseTime = closeTime,
            Timezone = "Asia/Kolkata",
            IsActive = true,
            VerificationStatus = VerificationStatuses.Verified
        };

        db.Users.AddRange(driver, owner);
        db.HostListings.Add(listing);
        await db.SaveChangesAsync();
        return (driver, owner, listing);
    }

    [Fact]
    public async Task Create_RejectsPastBookingsAndInvalidDuration()
    {
        await using var db = CreateInMemoryDb();
        var (driver, _, listing) = await SeedAsync(db);
        var controller = CreateController(db, driver.Id, UserRoles.Driver);

        var pastResult = await controller.Create(new CreateBookingRequest(
            listing.Id,
            DateTimeOffset.UtcNow.AddMinutes(-10),
            DateTimeOffset.UtcNow.AddMinutes(50),
            10m), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(pastResult);

        var endBeforeStart = await controller.Create(new CreateBookingRequest(
            listing.Id,
            DateTimeOffset.UtcNow.AddHours(2),
            DateTimeOffset.UtcNow.AddHours(1),
            10m), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(endBeforeStart);
    }

    [Fact]
    public async Task Create_RejectsSlotOutsideOperatingHours()
    {
        await using var db = CreateInMemoryDb();
        var (driver, _, listing) = await SeedAsync(
            db,
            is24Hours: false,
            openTime: new TimeOnly(9, 0),
            closeTime: new TimeOnly(18, 0));

        var controller = CreateController(db, driver.Id, UserRoles.Driver);
        // Tomorrow 20:00 IST == 14:30 UTC (outside 09:00-18:00 IST)
        var tomorrow = DateTimeOffset.UtcNow.Date.AddDays(1);
        var startUtc = new DateTimeOffset(tomorrow.Year, tomorrow.Month, tomorrow.Day, 14, 30, 0, TimeSpan.Zero);
        var endUtc = startUtc.AddHours(1);

        var result = await controller.Create(
            new CreateBookingRequest(listing.Id, startUtc, endUtc, 10m),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Create_SnapshotsPrice_AndRevealsExactHomeAddressAfterConfirmation()
    {
        await using var db = CreateInMemoryDb();
        var (driver, _, listing) = await SeedAsync(db, price: 15m, hostType: HostTypes.Home);
        var controller = CreateController(db, driver.Id, UserRoles.Driver);

        var startUtc = DateTimeOffset.UtcNow.AddHours(2);
        var createRes = Assert.IsType<CreatedAtActionResult>(
            await controller.Create(
                new CreateBookingRequest(listing.Id, startUtc, startUtc.AddHours(1), 8m),
                CancellationToken.None));

        var dto = Assert.IsType<BookingResponse>(createRes.Value);
        Assert.Equal(15m, dto.PricePerKwhSnapshot);
        Assert.Equal(120m, dto.EstimatedCost);
        Assert.True(dto.AddressRevealed);
        Assert.Equal("42 Secret Lane", dto.DisplayAddress);

        // Host raises price later -> existing booking snapshot must NOT change.
        listing.PricePerKwh = 28m;
        await db.SaveChangesAsync();

        var reloaded = await db.Bookings.SingleAsync(b => b.Id == dto.Id);
        Assert.Equal(15m, reloaded.PricePerKwhSnapshot);
        Assert.Equal(120m, reloaded.EstimatedCost);
    }

    [Fact]
    public async Task ExpireOverdueBookings_ExpiresOnlyConfirmedWithoutOtpAfter15Minutes()
    {
        await using var db = CreateInMemoryDb();
        var (driver, _, listing) = await SeedAsync(db);
        var now = DateTimeOffset.UtcNow;

        var overdueNoOtp = new Booking
        {
            DriverId = driver.Id,
            HostListingId = listing.Id,
            StartTime = now.AddMinutes(-16),
            EndTime = now.AddMinutes(44),
            Status = BookingStatuses.Confirmed,
            OtpVerifiedAt = null
        };
        var withinGrace = new Booking
        {
            DriverId = driver.Id,
            HostListingId = listing.Id,
            StartTime = now.AddMinutes(-14),
            EndTime = now.AddMinutes(46),
            Status = BookingStatuses.Confirmed,
            OtpVerifiedAt = null
        };
        var alreadyVerified = new Booking
        {
            DriverId = driver.Id,
            HostListingId = listing.Id,
            StartTime = now.AddMinutes(-20),
            EndTime = now.AddMinutes(40),
            Status = BookingStatuses.Confirmed,
            OtpVerifiedAt = now.AddMinutes(-18)
        };

        db.Bookings.AddRange(overdueNoOtp, withinGrace, alreadyVerified);
        await db.SaveChangesAsync();

        var expiredCount = await BookingExpiryHelper.ExpireOverdueBookingsAsync(db, now);

        Assert.Equal(1, expiredCount);
        Assert.Equal(BookingStatuses.Expired, (await db.Bookings.FindAsync(overdueNoOtp.Id))!.Status);
        Assert.Equal(BookingStatuses.Confirmed, (await db.Bookings.FindAsync(withinGrace.Id))!.Status);
        Assert.Equal(BookingStatuses.Confirmed, (await db.Bookings.FindAsync(alreadyVerified.Id))!.Status);
    }

    [Fact]
    public async Task Cancel_AllowsOwnerDriver_AndBlocksOtherDriver()
    {
        await using var db = CreateInMemoryDb();
        var (driver, _, listing) = await SeedAsync(db);
        var ownerController = CreateController(db, driver.Id, UserRoles.Driver);

        var start = DateTimeOffset.UtcNow.AddHours(3);
        var created = Assert.IsType<BookingResponse>(
            Assert.IsType<CreatedAtActionResult>(
                await ownerController.Create(
                    new CreateBookingRequest(listing.Id, start, start.AddHours(1), 5m),
                    CancellationToken.None)).Value);

        var otherController = CreateController(db, Guid.NewGuid(), UserRoles.Driver);
        var forbidden = Assert.IsType<ObjectResult>(
            await otherController.Cancel(created.Id, CancellationToken.None));
        Assert.Equal(StatusCodes.Status403Forbidden, forbidden.StatusCode);

        var cancelled = Assert.IsType<BookingResponse>(
            Assert.IsType<OkObjectResult>(
                await ownerController.Cancel(created.Id, CancellationToken.None)).Value);
        Assert.Equal(BookingStatuses.Cancelled, cancelled.Status);
    }
}
