using ChargeNanban.Api.Controllers;
using ChargeNanban.Api.Data;
using ChargeNanban.Api.DTOs;
using ChargeNanban.Api.Entities;
using ChargeNanban.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ChargeNanban.Tests.Unit;

public class HostRankerTests
{
    private sealed class FakeRoutingService : IRoutingService
    {
        public Task<RouteResult> GetRouteAsync(
            double originLat, double originLon, double destLat, double destLon,
            CancellationToken cancellationToken = default)
        {
            var km = GeoPointHelper.HaversineDistanceKm(originLat, originLon, destLat, destLon);
            return Task.FromResult(new RouteResult(
                Math.Round(km, 2),
                Math.Round(km * 1.2, 1),
                "fake_haversine",
                false,
                [new RoutePoint(originLat, originLon), new RoutePoint(destLat, destLon)]));
        }
    }

    private static AppDbContext CreateInMemoryDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options);

    private static HostRankingCandidate Candidate(
        string title,
        double distanceKm,
        double detourKm,
        double kw,
        double price,
        double rating = 0,
        int ratingCount = 0,
        bool isAvailable = true) => new(
            Guid.NewGuid(),
            title,
            HostTypes.Hotel,
            distanceKm,
            detourKm,
            "osrm",
            false,
            kw,
            price,
            rating,
            ratingCount,
            isAvailable);

    [Fact]
    public void FilterAndRank_ExcludesUnreachableHosts()
    {
        var candidates = new[]
        {
            Candidate("Reachable Close", distanceKm: 40, detourKm: 2, kw: 7.4, price: 15),
            Candidate("Unreachable Far", distanceKm: 120, detourKm: 1, kw: 60, price: 10)
        };

        var (ranked, unreachable) = HostRanker.FilterAndRank(candidates, reachableKm: 80);

        Assert.Single(ranked);
        Assert.Equal("Reachable Close", ranked[0].Candidate.Title);
        Assert.Equal(1, unreachable);
    }

    [Fact]
    public void FilterAndRank_WhenNoHostIsReachable_ReturnsEmptyList()
    {
        var candidates = new[]
        {
            Candidate("Too Far 1", distanceKm: 50, detourKm: 2, kw: 22, price: 15),
            Candidate("Too Far 2", distanceKm: 90, detourKm: 4, kw: 50, price: 12)
        };

        var (ranked, unreachable) = HostRanker.FilterAndRank(candidates, reachableKm: 30);

        Assert.Empty(ranked);
        Assert.Equal(2, unreachable);
    }

    [Fact]
    public void FilterAndRank_PrefersLowDetourFastCheapOpenHost()
    {
        var candidates = new[]
        {
            Candidate("Best Overall", distanceKm: 25, detourKm: 1, kw: 50, price: 14, rating: 4.8, ratingCount: 12, isAvailable: true),
            Candidate("Worst Overall", distanceKm: 25, detourKm: 15, kw: 3.3, price: 30, rating: 2.0, ratingCount: 5, isAvailable: false)
        };

        var (ranked, _) = HostRanker.FilterAndRank(candidates, reachableKm: 100);

        Assert.Equal(2, ranked.Count);
        Assert.Equal("Best Overall", ranked[0].Candidate.Title);
        Assert.Equal(1, ranked[0].Rank);
        Assert.True(ranked[0].Breakdown.TotalScore > ranked[1].Breakdown.TotalScore);
    }

    [Fact]
    public void FilterAndRank_HandlesAllTiedMetricsWithoutDivideByZero_AndAppliesNeutralPriorForNewHosts()
    {
        var candidates = new[]
        {
            Candidate("New Host", distanceKm: 20, detourKm: 3, kw: 11, price: 15, rating: 0, ratingCount: 0, isAvailable: true),
            Candidate("Low Rated Host", distanceKm: 20, detourKm: 3, kw: 11, price: 15, rating: 2.0, ratingCount: 8, isAvailable: true)
        };

        var (ranked, _) = HostRanker.FilterAndRank(candidates, reachableKm: 50);

        Assert.Equal(1.0, ranked[0].Breakdown.DetourScore);
        Assert.Equal(1.0, ranked[0].Breakdown.SpeedScore);
        Assert.Equal(1.0, ranked[0].Breakdown.PriceScore);
        // New host gets neutral prior 3.5/5 = 0.70, beating 2.0/5 = 0.40!
        Assert.Equal("New Host", ranked[0].Candidate.Title);
        Assert.Equal(0.7, ranked[0].Breakdown.RatingScore);
    }

    [Fact]
    public async Task RankHostsEndpoint_IncludesDetourInNeededKwh_AndExplainsWhenNoneReachable()
    {
        await using var db = CreateInMemoryDb();
        db.HostListings.Add(new HostListing
        {
            Id = Guid.NewGuid(),
            OwnerId = Guid.NewGuid(),
            Title = "Chengalpattu Stay",
            HostType = HostTypes.Hotel,
            AddressLine = "GST Road",
            City = "Chengalpattu",
            // ~55 km south of Chennai along the route to Puducherry
            Location = GeoPointHelper.FromLatLon(12.69, 79.98),
            ChargerKw = 22m,
            PlugType = PlugTypes.Type2,
            PricePerKwh = 16m,
            Is24Hours = true,
            IsActive = true,
            VerificationStatus = VerificationStatuses.Verified
        });
        await db.SaveChangesAsync();

        var controller = new RangeController(db, new FakeRoutingService());

        // Case 1: 15% of 40 kWh = 6 kWh, reserve = 4 kWh -> reachable = (6-4)*6.5 = 13 km -> host NOT reachable!
        var unreachableRes = Assert.IsType<OkObjectResult>(
            await controller.RankHosts(new RankHostsRequest(
                BatteryCapacityKwh: 40,
                CurrentPercent: 15,
                EfficiencyKmPerKwh: 6.5,
                OriginLat: 13.0827,
                OriginLon: 80.2707,
                DestLat: 11.9416,
                DestLon: 79.8083), CancellationToken.None));

        var unreachableDto = Assert.IsType<RankHostsResponse>(unreachableRes.Value);
        Assert.Empty(unreachableDto.RankedHosts);
        Assert.Equal(1, unreachableDto.UnreachableCount);
        Assert.Contains("No verified hosts are reachable", unreachableDto.Message);

        // Case 2: 50% of 40 kWh = 20 kWh, reserve = 4 kWh -> reachable = 104 km -> host IS reachable!
        var reachableRes = Assert.IsType<OkObjectResult>(
            await controller.RankHosts(new RankHostsRequest(
                BatteryCapacityKwh: 40,
                CurrentPercent: 50,
                EfficiencyKmPerKwh: 6.5,
                OriginLat: 13.0827,
                OriginLon: 80.2707,
                DestLat: 11.9416,
                DestLon: 79.8083), CancellationToken.None));

        var reachableDto = Assert.IsType<RankHostsResponse>(reachableRes.Value);
        Assert.Single(reachableDto.RankedHosts);
        var host = reachableDto.RankedHosts[0];
        Assert.Equal("Chengalpattu Stay", host.Title);
        Assert.True(host.NeededKwhWithDetour >= reachableDto.DirectCalculation.NeededKwh);
    }
}
