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
using Microsoft.Extensions.Options;

namespace ChargeNanban.Tests.Unit;

public class SessionAndOtpTests
{
    private const string TestOtpSecret = "test-only-separate-otp-hmac-secret-32+chars!";

    private static OtpService CreateOtpService() =>
        new(Options.Create(new OtpOptions
        {
            HmacSecret = TestOtpSecret,
            OpenMinutesBeforeStart = 15,
            MaxAttempts = 5
        }));

    private static AppDbContext CreateInMemoryDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options);

    private static SessionsController CreateController(AppDbContext db, Guid userId, string role)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim("sub", userId.ToString()),
            new Claim("role", role)
        ], "TestAuth");

        return new SessionsController(db, CreateOtpService())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };
    }

    private static async Task<(User Driver, User HostOwner, HostListing Listing, Booking Booking)> SeedAsync(
        AppDbContext db,
        TimeSpan startOffset,
        decimal chargerKw = 7.4m,
        decimal priceSnapshot = 16m)
    {
        var driver = new User { FullName = "Driver", Email = $"d-{Guid.NewGuid():N}@t.local", PasswordHash = "h", Role = UserRoles.Driver };
        var owner = new User { FullName = "Host", Email = $"h-{Guid.NewGuid():N}@t.local", PasswordHash = "h", Role = UserRoles.Host };
        var listing = new HostListing
        {
            OwnerId = owner.Id,
            Title = "Test Charger",
            HostType = HostTypes.Hotel,
            AddressLine = "Test Road",
            City = "Chennai",
            Location = GeoPointHelper.FromLatLon(13.08, 80.27),
            ChargerKw = chargerKw,
            PlugType = PlugTypes.Type2,
            PricePerKwh = 25m, // Different from snapshot to verify session uses booking snapshot!
            Is24Hours = true,
            IsActive = true,
            VerificationStatus = VerificationStatuses.Verified
        };
        var start = DateTimeOffset.UtcNow.Add(startOffset);
        var booking = new Booking
        {
            DriverId = driver.Id,
            HostListingId = listing.Id,
            StartTime = start,
            EndTime = start.AddHours(1),
            Status = BookingStatuses.Confirmed,
            PricePerKwhSnapshot = priceSnapshot,
            EstimatedKwh = 10m,
            EstimatedCost = 10m * priceSnapshot
        };

        db.Users.AddRange(driver, owner);
        db.HostListings.Add(listing);
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        return (driver, owner, listing, booking);
    }

    [Fact]
    public void OtpService_ProducesDifferentHmacsPerBooking_AndVerifiesSafely()
    {
        var service = CreateOtpService();
        var b1 = Guid.NewGuid();
        var b2 = Guid.NewGuid();

        var h1 = service.ComputeHmac(b1, "123456");
        var h2 = service.ComputeHmac(b2, "123456");

        Assert.NotEqual("123456", h1);
        Assert.NotEqual(h1, h2);
        Assert.True(service.VerifyOtp(b1, "123456", h1));
        Assert.False(service.VerifyOtp(b1, "654321", h1));
        Assert.False(service.VerifyOtp(b2, "123456", h1));
    }

    [Fact]
    public async Task ShowOtp_BlocksTooEarly_AndStoresOnlyHmacWhenWithinWindow()
    {
        await using var db = CreateInMemoryDb();
        var (driver, _, _, tooEarlyBooking) = await SeedAsync(db, TimeSpan.FromHours(2));
        var controller = CreateController(db, driver.Id, UserRoles.Driver);

        var earlyResult = await controller.ShowOtp(tooEarlyBooking.Id, CancellationToken.None);
        Assert.IsType<BadRequestObjectResult>(earlyResult);

        var (_, _, _, readyBooking) = await SeedAsync(db, TimeSpan.FromMinutes(5));
        var readyController = CreateController(db, readyBooking.DriverId, UserRoles.Driver);
        var okResult = Assert.IsType<OkObjectResult>(
            await readyController.ShowOtp(readyBooking.Id, CancellationToken.None));

        var otpDto = Assert.IsType<GenerateOtpResponse>(okResult.Value);
        Assert.Matches(@"^\d{6}$", otpDto.Otp);

        var reloaded = await db.Bookings.SingleAsync(b => b.Id == readyBooking.Id);
        Assert.NotNull(reloaded.OtpHash);
        Assert.NotEqual(otpDto.Otp, reloaded.OtpHash);
    }

    [Fact]
    public async Task FullSessionLifecycle_EnforcesWrongOtpLimit_MaxEnergyWarning_ConfirmOrDispute_AndMockPay()
    {
        await using var db = CreateInMemoryDb();
        var (driver, owner, _, booking) = await SeedAsync(db, TimeSpan.FromMinutes(2), chargerKw: 7.4m, priceSnapshot: 16m);

        var driverController = CreateController(db, driver.Id, UserRoles.Driver);
        var hostController = CreateController(db, owner.Id, UserRoles.Host);

        // 1. Driver generates OTP
        var otpDto = Assert.IsType<GenerateOtpResponse>(
            Assert.IsType<OkObjectResult>(
                await driverController.ShowOtp(booking.Id, CancellationToken.None)).Value);

        // 2. Host enters wrong OTP -> fails & increments attempts
        var wrongOtp = otpDto.Otp == "000000" ? "111111" : "000000";
        Assert.IsType<BadRequestObjectResult>(
            await hostController.StartSession(new StartSessionRequest(booking.Id, wrongOtp), CancellationToken.None));
        Assert.Equal(1, (await db.Bookings.SingleAsync(b => b.Id == booking.Id)).OtpAttempts);

        // 3. Different host cannot start session (403)
        var otherHost = CreateController(db, Guid.NewGuid(), UserRoles.Host);
        var forbidden = Assert.IsType<ObjectResult>(
            await otherHost.StartSession(new StartSessionRequest(booking.Id, otpDto.Otp), CancellationToken.None));
        Assert.Equal(StatusCodes.Status403Forbidden, forbidden.StatusCode);

        // 4. Right host verifies OTP -> session starts, hash cleared
        var startRes = Assert.IsType<ObjectResult>(
            await hostController.StartSession(new StartSessionRequest(booking.Id, otpDto.Otp), CancellationToken.None));
        Assert.Equal(StatusCodes.Status201Created, startRes.StatusCode);
        Assert.Null((await db.Bookings.SingleAsync(b => b.Id == booking.Id)).OtpHash);

        // 5. Host ends session with unrealistic 25 kWh in ~0 seconds -> warning flag MUST trigger!
        var endDto = Assert.IsType<ChargingSessionResponse>(
            Assert.IsType<OkObjectResult>(
                await hostController.EndSession(booking.Id, new EndSessionRequest(25m), CancellationToken.None)).Value);
        Assert.True(endDto.ExceedsTheoreticalMax);
        Assert.NotNull(endDto.WarningMessage);
        Assert.Equal(16m, endDto.UnitPriceSnapshot);
        Assert.Equal(400m, endDto.TotalCost);

        // 6. Driver cannot MOCK pay before confirming units
        Assert.IsType<BadRequestObjectResult>(
            await driverController.PayMock(booking.Id, CancellationToken.None));

        // 7. Driver disputes -> MOCK pay STILL blocked
        var disputed = Assert.IsType<ChargingSessionResponse>(
            Assert.IsType<OkObjectResult>(
                await driverController.DisputeUnits(
                    booking.Id,
                    new DisputeUnitsRequest("Meter reading is much higher than expected."),
                    CancellationToken.None)).Value);
        Assert.Equal(ConfirmationStatuses.Disputed, disputed.DriverConfirmationStatus);
        Assert.IsType<BadRequestObjectResult>(
            await driverController.PayMock(booking.Id, CancellationToken.None));

        // 8. Driver confirms -> MOCK payment succeeds once, rejects duplicate pay
        Assert.IsType<OkObjectResult>(
            await driverController.ConfirmUnits(booking.Id, CancellationToken.None));
        var paid = Assert.IsType<ChargingSessionResponse>(
            Assert.IsType<OkObjectResult>(
                await driverController.PayMock(booking.Id, CancellationToken.None)).Value);
        Assert.Equal("MOCK", paid.PaymentMode);
        Assert.Equal(PaymentStatuses.PaidMock, paid.PaymentStatus);
        Assert.StartsWith("MOCK-", paid.PaymentReference);

        Assert.IsType<ConflictObjectResult>(
            await driverController.PayMock(booking.Id, CancellationToken.None));
    }
}
