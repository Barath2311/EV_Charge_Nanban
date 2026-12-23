using ChargeNanban.Api.Controllers;
using ChargeNanban.Api.Data;
using ChargeNanban.Api.DTOs;
using ChargeNanban.Api.Entities;
using ChargeNanban.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ChargeNanban.Tests.Unit;

public class SearchAndPrivacyTests
{
    private static AppDbContext CreateInMemoryDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options);

    private static HostListing MakeListing(
        string title,
        string hostType,
        double lat,
        double lon,
        string status = VerificationStatuses.Verified,
        bool isActive = true,
        decimal chargerKw = 7.4m,
        string plugType = PlugTypes.Type2,
        decimal price = 15m,
        bool is24Hours = true,
        TimeOnly? open = null,
        TimeOnly? close = null) => new()
    {
        Id = Guid.NewGuid(),
        OwnerId = Guid.NewGuid(),
        Title = title,
        HostType = hostType,
        AddressLine = "123 Secret Street",
        City = "Chennai",
        Location = GeoPointHelper.FromLatLon(lat, lon),
        ChargerKw = chargerKw,
        PlugType = plugType,
        PricePerKwh = price,
        Is24Hours = is24Hours,
        OpenTime = open,
        CloseTime = close,
        Timezone = "Asia/Kolkata",
        IsActive = isActive,
        VerificationStatus = status
    };

    [Fact]
    public void PrivacyHelper_MasksHomeHostDeterministically_AndKeepsBusinessExact()
    {
        var home = MakeListing("Cozy Home", HostTypes.Home, 13.0827, 80.2707);
        var hotel = MakeListing("Grand Hotel", HostTypes.Hotel, 13.0827, 80.2707);

        var masked1 = PrivacyHelper.MaskListingLocation(home);
        var masked2 = PrivacyHelper.MaskListingLocation(home);

        Assert.True(masked1.IsApproximate);
        Assert.Equal(masked1.Latitude, masked2.Latitude);
        Assert.Equal(masked1.Longitude, masked2.Longitude);
        Assert.DoesNotContain("123 Secret Street", masked1.DisplayAddress);
        Assert.NotEqual(13.0827, masked1.Latitude);

        var hotelInfo = PrivacyHelper.MaskListingLocation(hotel);
        Assert.False(hotelInfo.IsApproximate);
        Assert.Equal(13.0827, hotelInfo.Latitude);
        Assert.Equal(80.2707, hotelInfo.Longitude);
        Assert.Equal("123 Secret Street", hotelInfo.DisplayAddress);
    }

    [Fact]
    public void AvailabilityHelper_HandlesDaytimeAndOvernightSchedulesInIst()
    {
        var daytime = MakeListing("Day", HostTypes.Market, 13, 80, is24Hours: false,
            open: new TimeOnly(9, 0), close: new TimeOnly(21, 0));

        // 10:00 IST == 04:30 UTC
        Assert.True(AvailabilityHelper.IsOpenAt(daytime, new DateTimeOffset(2026, 12, 23, 4, 30, 0, TimeSpan.Zero)));
        // 22:00 IST == 16:30 UTC
        Assert.False(AvailabilityHelper.IsOpenAt(daytime, new DateTimeOffset(2026, 12, 23, 16, 30, 0, TimeSpan.Zero)));

        var overnight = MakeListing("Night", HostTypes.Home, 13, 80, is24Hours: false,
            open: new TimeOnly(22, 0), close: new TimeOnly(6, 0));

        // 23:30 IST == 18:00 UTC -> OPEN
        Assert.True(AvailabilityHelper.IsOpenAt(overnight, new DateTimeOffset(2026, 12, 23, 18, 0, 0, TimeSpan.Zero)));
        // 04:00 IST == 22:30 UTC (prev day) -> OPEN
        Assert.True(AvailabilityHelper.IsOpenAt(overnight, new DateTimeOffset(2026, 12, 22, 22, 30, 0, TimeSpan.Zero)));
        // 12:00 IST == 06:30 UTC -> CLOSED
        Assert.False(AvailabilityHelper.IsOpenAt(overnight, new DateTimeOffset(2026, 12, 23, 6, 30, 0, TimeSpan.Zero)));
    }

    [Fact]
    public async Task SearchHosts_ReturnsOnlyVerifiedActiveMatches_WithinRadius_AndMasksHomeAddress()
    {
        await using var db = CreateInMemoryDb();
        db.HostListings.AddRange(
            MakeListing("Verified Hotel", HostTypes.Hotel, 13.0827, 80.2707, chargerKw: 22m, plugType: PlugTypes.Ccs2, price: 18m),
            MakeListing("Verified Home", HostTypes.Home, 13.0900, 80.2750, chargerKw: 7.4m, plugType: PlugTypes.Type2, price: 12m),
            MakeListing("Pending Hotel", HostTypes.Hotel, 13.0830, 80.2710, status: VerificationStatuses.Pending),
            MakeListing("Paused Hotel", HostTypes.Hotel, 13.0830, 80.2710, isActive: false),
            MakeListing("Too Far Host", HostTypes.Hotel, 11.0168, 76.9558) // Coimbatore (~430 km away)
        );
        await db.SaveChangesAsync();

        var controller = new SearchController(db);
        var result = Assert.IsType<OkObjectResult>(
            await controller.SearchHosts(lat: 13.0827, lon: 80.2707, radiusKm: 15));

        var items = Assert.IsAssignableFrom<IEnumerable<PublicHostListingResponse>>(result.Value).ToList();
        Assert.Equal(2, items.Count);
        Assert.Equal("Verified Hotel", items[0].Title);
        Assert.False(items[0].IsApproximateLocation);
        Assert.Equal("Verified Home", items[1].Title);
        Assert.True(items[1].IsApproximateLocation);
        Assert.DoesNotContain("123 Secret Street", items[1].DisplayAddress);
    }

    [Fact]
    public async Task SearchHosts_AppliesTypePlugKwAndPriceFilters()
    {
        await using var db = CreateInMemoryDb();
        db.HostListings.AddRange(
            MakeListing("Fast CCS2", HostTypes.Hotel, 13.0827, 80.2707, chargerKw: 60m, plugType: PlugTypes.Ccs2, price: 20m),
            MakeListing("Slow Type2", HostTypes.Restaurant, 13.0827, 80.2707, chargerKw: 7.4m, plugType: PlugTypes.Type2, price: 12m),
            MakeListing("Expensive CCS2", HostTypes.Hotel, 13.0827, 80.2707, chargerKw: 50m, plugType: PlugTypes.Ccs2, price: 35m)
        );
        await db.SaveChangesAsync();

        var controller = new SearchController(db);
        var result = Assert.IsType<OkObjectResult>(
            await controller.SearchHosts(
                lat: 13.0827,
                lon: 80.2707,
                radiusKm: 10,
                hostType: HostTypes.Hotel,
                plugType: PlugTypes.Ccs2,
                minKw: 30m,
                maxPrice: 25m));

        var items = Assert.IsAssignableFrom<IEnumerable<PublicHostListingResponse>>(result.Value).ToList();
        Assert.Single(items);
        Assert.Equal("Fast CCS2", items[0].Title);
    }
}
