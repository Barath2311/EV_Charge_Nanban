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

public class HostListingsTests
{
    private static AppDbContext CreateInMemoryDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options);

    private static HostListingsController CreateController(AppDbContext db, Guid userId, string role = UserRoles.Host)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim("sub", userId.ToString()),
            new Claim("role", role)
        ], "TestAuth");

        return new HostListingsController(db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };
    }

    private static UpsertHostListingRequest ValidRequest(
        string hostType = HostTypes.Hotel,
        string plugType = PlugTypes.Type2,
        bool is24Hours = false,
        string? openTime = "08:00",
        string? closeTime = "22:00",
        decimal chargerKw = 7.4m,
        double lat = 13.0827,
        double lon = 80.2707) => new(
            Title: "Green Stay Hotel Charger",
            HostType: hostType,
            Description: "Covered parking near lobby",
            AddressLine: "12 Anna Salai, Teynampet",
            City: "Chennai",
            Latitude: lat,
            Longitude: lon,
            ChargerKw: chargerKw,
            PlugType: plugType,
            PricePerKwh: 16.5m,
            Is24Hours: is24Hours,
            OpenTime: openTime,
            CloseTime: closeTime,
            Timezone: "Asia/Kolkata");

    [Fact]
    public void GeoPointHelper_PreservesLatLonOrderAgainstPostGisLonLat()
    {
        var point = GeoPointHelper.FromLatLon(latitude: 13.0827, longitude: 80.2707);

        // PostGIS stores (X = longitude, Y = latitude) with SRID 4326.
        Assert.Equal(80.2707, point.X);
        Assert.Equal(13.0827, point.Y);
        Assert.Equal(4326, point.SRID);

        var (lat, lon) = GeoPointHelper.ToLatLon(point);
        Assert.Equal(13.0827, lat);
        Assert.Equal(80.2707, lon);
    }

    [Fact]
    public async Task Create_SavesPendingListingWithExpectedCoordinatesAndHours()
    {
        await using var db = CreateInMemoryDb();
        var hostId = Guid.NewGuid();
        var controller = CreateController(db, hostId);

        var result = await controller.Create(ValidRequest(), CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result);
        var dto = Assert.IsType<HostListingResponse>(created.Value);

        Assert.Equal(hostId, dto.OwnerId);
        Assert.Equal(VerificationStatuses.Pending, dto.VerificationStatus);
        Assert.True(dto.IsActive);
        Assert.Equal(13.0827, dto.Latitude);
        Assert.Equal(80.2707, dto.Longitude);
        Assert.Equal("08:00", dto.OpenTime);
        Assert.Equal("22:00", dto.CloseTime);
    }

    [Theory]
    [InlineData("mall", PlugTypes.Type2, false, "08:00", "22:00")]
    [InlineData(HostTypes.Home, "chademo", false, "08:00", "22:00")]
    [InlineData(HostTypes.Home, PlugTypes.Type2, false, null, "22:00")]
    [InlineData(HostTypes.Home, PlugTypes.Type2, false, "09:00", "09:00")]
    public async Task Create_RejectsInvalidTypesOrHours(
        string hostType,
        string plugType,
        bool is24Hours,
        string? openTime,
        string? closeTime)
    {
        await using var db = CreateInMemoryDb();
        var controller = CreateController(db, Guid.NewGuid());

        var result = await controller.Create(
            ValidRequest(hostType, plugType, is24Hours, openTime, closeTime),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(db.HostListings);
    }

    [Fact]
    public async Task Update_ByDifferentHost_Returns403Forbidden()
    {
        await using var db = CreateInMemoryDb();
        var ownerId = Guid.NewGuid();
        var otherHostId = Guid.NewGuid();

        var ownerController = CreateController(db, ownerId);
        var createResult = Assert.IsType<CreatedAtActionResult>(
            await ownerController.Create(ValidRequest(), CancellationToken.None));
        var created = Assert.IsType<HostListingResponse>(createResult.Value);

        var otherController = CreateController(db, otherHostId);
        var updateResult = await otherController.Update(created.Id, ValidRequest(), CancellationToken.None);

        var forbidden = Assert.IsType<ObjectResult>(updateResult);
        Assert.Equal(StatusCodes.Status403Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Update_ChangingPhysicalDetails_ResetsVerifiedListingToPending()
    {
        await using var db = CreateInMemoryDb();
        var hostId = Guid.NewGuid();
        var controller = CreateController(db, hostId);

        var createResult = Assert.IsType<CreatedAtActionResult>(
            await controller.Create(ValidRequest(chargerKw: 7.4m), CancellationToken.None));
        var created = Assert.IsType<HostListingResponse>(createResult.Value);

        var entity = await db.HostListings.SingleAsync(h => h.Id == created.Id);
        entity.VerificationStatus = VerificationStatuses.Verified;
        entity.VerifiedBy = Guid.NewGuid();
        entity.VerifiedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();

        // Changing price alone keeps verification intact.
        var priceOnly = ValidRequest(chargerKw: 7.4m) with { PricePerKwh = 19m };
        var priceUpdate = Assert.IsType<OkObjectResult>(
            await controller.Update(created.Id, priceOnly, CancellationToken.None));
        Assert.Equal(VerificationStatuses.Verified, Assert.IsType<HostListingResponse>(priceUpdate.Value).VerificationStatus);

        // Changing charger kW resets verification back to pending.
        var kwChanged = ValidRequest(chargerKw: 22m);
        var kwUpdate = Assert.IsType<OkObjectResult>(
            await controller.Update(created.Id, kwChanged, CancellationToken.None));
        var updatedDto = Assert.IsType<HostListingResponse>(kwUpdate.Value);
        Assert.Equal(VerificationStatuses.Pending, updatedDto.VerificationStatus);
        Assert.Null(updatedDto.VerifiedAt);
    }
}
