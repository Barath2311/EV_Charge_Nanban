using ChargeNanban.Api.Data;
using ChargeNanban.Api.DTOs;
using ChargeNanban.Api.Entities;
using ChargeNanban.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ChargeNanban.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/range")]
public class RangeController(
    AppDbContext dbContext,
    IRoutingService routingService,
    IMlRangeClient? mlRangeClient = null) : ControllerBase
{
    private const int MaxOsrmShortlist = 8;

    [HttpPost("compare-ml")]
    public async Task<IActionResult> CompareWithMl(
        [FromBody] MlCompareRequest request,
        CancellationToken cancellationToken)
    {
        var ruleBased = RangeCalculator.Calculate(new RangeCalculationInput(
            BatteryCapacityKwh: request.BatteryCapacityKwh,
            CurrentPercent: request.CurrentPercent,
            EfficiencyKmPerKwh: request.EfficiencyKmPerKwh,
            DistanceKm: request.DistanceKm));

        MlPredictResponsePayload? prediction = null;
        if (mlRangeClient is not null)
        {
            prediction = await mlRangeClient.PredictAsync(
                new MlPredictRequestPayload(
                    DistanceKm: request.DistanceKm,
                    BaseEfficiencyKmPerKwh: request.EfficiencyKmPerKwh,
                    AvgSpeedKmh: request.AvgSpeedKmh,
                    ElevationGainM: request.ElevationGainM,
                    AmbientTempC: request.AmbientTempC,
                    AcOn: request.AcOn,
                    ExtraPayloadKg: request.ExtraPayloadKg,
                    BatteryCapacityKwh: request.BatteryCapacityKwh),
                cancellationToken);
        }

        var message = prediction is null
            ? "Optional ML service (FastAPI on :8000) is not running — showing rule-based calculation only."
            : "Side-by-side comparison ready. ML estimate uses a model trained ONLY on SIMULATED synthetic data.";

        return Ok(new MlCompareResponse(
            MlAvailable: prediction is not null,
            Message: message,
            RuleBased: ruleBased,
            MlPrediction: prediction));
    }

    [HttpPost("check")]
    public async Task<IActionResult> CheckRange(
        [FromBody] RangeCheckRequest request,
        CancellationToken cancellationToken)
    {
        var route = await routingService.GetRouteAsync(
            request.OriginLat,
            request.OriginLon,
            request.DestLat,
            request.DestLon,
            cancellationToken);

        var calculation = RangeCalculator.Calculate(new RangeCalculationInput(
            BatteryCapacityKwh: request.BatteryCapacityKwh,
            CurrentPercent: request.CurrentPercent,
            EfficiencyKmPerKwh: request.EfficiencyKmPerKwh,
            DistanceKm: route.DistanceKm,
            DetourKm: request.DetourKm,
            ChargerKw: request.ChargerKw));

        return Ok(new RangeCheckResponse(route, calculation));
    }

    [HttpPost("rank-hosts")]
    public async Task<IActionResult> RankHosts(
        [FromBody] RankHostsRequest request,
        CancellationToken cancellationToken)
    {
        string? normalizedPlug = null;
        if (!string.IsNullOrWhiteSpace(request.PlugType))
        {
            normalizedPlug = request.PlugType.Trim().ToLowerInvariant();
            if (!PlugTypes.All.Contains(normalizedPlug))
            {
                return BadRequest(new
                {
                    message = $"Invalid plugType. Allowed values: {string.Join(", ", PlugTypes.All)}."
                });
            }
        }

        var directRoute = await routingService.GetRouteAsync(
            request.OriginLat,
            request.OriginLon,
            request.DestLat,
            request.DestLon,
            cancellationToken);

        var directCalc = RangeCalculator.Calculate(new RangeCalculationInput(
            BatteryCapacityKwh: request.BatteryCapacityKwh,
            CurrentPercent: request.CurrentPercent,
            EfficiencyKmPerKwh: request.EfficiencyKmPerKwh,
            DistanceKm: directRoute.DistanceKm));

        var query = dbContext.HostListings
            .AsNoTracking()
            .Where(h => h.VerificationStatus == VerificationStatuses.Verified && h.IsActive);

        if (normalizedPlug is not null)
        {
            query = query.Where(h => h.PlugType == normalizedPlug);
        }

        var verifiedHosts = await query.ToListAsync(cancellationToken);
        var checkTimeUtc = request.RequestedAtUtc ?? DateTimeOffset.UtcNow;

        if (verifiedHosts.Count == 0)
        {
            return Ok(new RankHostsResponse(
                directRoute,
                directCalc,
                directCalc.ReachableKm,
                TotalVerifiedHostsChecked: 0,
                UnreachableCount: 0,
                Message: "No verified active hosts match your filters yet.",
                RankedHosts: []));
        }

        var directStraightKm = GeoPointHelper.HaversineDistanceKm(
            request.OriginLat, request.OriginLon,
            request.DestLat, request.DestLon);

        // Step 1: Pre-filter using Haversine distance against reachable_km and shortlist the top 8
        // by straight-line detour to avoid rate-limiting the free public OSRM server.
        var preFiltered = verifiedHosts
            .Select(host =>
            {
                var (lat, lon) = GeoPointHelper.ToLatLon(host.Location);
                var originToHostStraight = GeoPointHelper.HaversineDistanceKm(
                    request.OriginLat, request.OriginLon, lat, lon);
                var hostToDestStraight = GeoPointHelper.HaversineDistanceKm(
                    lat, lon, request.DestLat, request.DestLon);
                var straightDetour = Math.Max(0.0, originToHostStraight + hostToDestStraight - directStraightKm);
                var isAvailable = AvailabilityHelper.IsOpenAt(host, checkTimeUtc);

                return (Host: host, Lat: lat, Lon: lon, OriginKm: originToHostStraight, StraightDetour: straightDetour, IsAvailable: isAvailable);
            })
            .Where(x => !request.OpenNowOnly || x.IsAvailable)
            .ToList();

        var reachableShortlist = preFiltered
            .Where(x => x.OriginKm <= directCalc.ReachableKm + 1e-6)
            .OrderBy(x => x.StraightDetour)
            .Take(MaxOsrmShortlist)
            .ToList();

        var filteredOutEarly = preFiltered.Count - reachableShortlist.Count;

        // Step 2: Refine shortlisted hosts with OSRM road distance & detour (with Haversine fallback).
        var candidates = new List<HostRankingCandidate>(reachableShortlist.Count);
        var hostMap = new Dictionary<Guid, HostListing>();

        foreach (var item in reachableShortlist)
        {
            var leg1 = await routingService.GetRouteAsync(
                request.OriginLat, request.OriginLon,
                item.Lat, item.Lon,
                cancellationToken);

            var leg2 = await routingService.GetRouteAsync(
                item.Lat, item.Lon,
                request.DestLat, request.DestLon,
                cancellationToken);

            var detourKm = Math.Max(0.0, leg1.DistanceKm + leg2.DistanceKm - directRoute.DistanceKm);
            var isFallback = leg1.IsFallback || leg2.IsFallback;
            var routeSource = isFallback ? "haversine_estimate" : "osrm";

            hostMap[item.Host.Id] = item.Host;
            candidates.Add(new HostRankingCandidate(
                HostId: item.Host.Id,
                Title: item.Host.Title,
                HostType: item.Host.HostType,
                DistanceFromOriginKm: Math.Round(leg1.DistanceKm, 2),
                DetourKm: Math.Round(detourKm, 2),
                RouteSource: routeSource,
                IsRouteFallback: isFallback,
                ChargerKw: (double)item.Host.ChargerKw,
                PricePerKwh: (double)item.Host.PricePerKwh,
                AvgRating: (double)item.Host.AvgRating,
                RatingCount: item.Host.RatingCount,
                IsAvailable: item.IsAvailable));
        }

        // Step 3: Strict road-distance reachability check + normalized weighted ranking.
        var (ranked, unreachableAfterRouting) = HostRanker.FilterAndRank(
            candidates,
            directCalc.ReachableKm);

        var totalUnreachable = filteredOutEarly + unreachableAfterRouting;

        var responses = ranked.Select(entry =>
        {
            var host = hostMap[entry.Candidate.HostId];
            var (maskedLat, maskedLon, displayAddress, isApprox) = PrivacyHelper.MaskListingLocation(host);

            var detourCalc = RangeCalculator.Calculate(new RangeCalculationInput(
                BatteryCapacityKwh: request.BatteryCapacityKwh,
                CurrentPercent: request.CurrentPercent,
                EfficiencyKmPerKwh: request.EfficiencyKmPerKwh,
                DistanceKm: directRoute.DistanceKm,
                DetourKm: entry.Candidate.DetourKm,
                ChargerKw: (double)host.ChargerKw));

            var estimatedCost = Math.Round((decimal)detourCalc.ShortfallKwh * host.PricePerKwh, 2);

            return new RankedHostResponse(
                Rank: entry.Rank,
                HostId: host.Id,
                Title: host.Title,
                HostType: host.HostType,
                DisplayAddress: displayAddress,
                City: host.City,
                Latitude: maskedLat,
                Longitude: maskedLon,
                IsApproximateLocation: isApprox,
                ChargerKw: host.ChargerKw,
                PlugType: host.PlugType,
                PricePerKwh: host.PricePerKwh,
                Is24Hours: host.Is24Hours,
                OpenTime: host.OpenTime?.ToString("HH:mm"),
                CloseTime: host.CloseTime?.ToString("HH:mm"),
                IsAvailable: entry.Candidate.IsAvailable,
                AvgRating: host.AvgRating,
                RatingCount: host.RatingCount,
                DistanceFromOriginKm: entry.Candidate.DistanceFromOriginKm,
                DetourKm: entry.Candidate.DetourKm,
                NeededKwhWithDetour: detourCalc.NeededKwh,
                ShortfallKwhWithDetour: detourCalc.ShortfallKwh,
                EstimatedChargingMinutes: detourCalc.EstimatedChargingMinutes ?? 0,
                EstimatedChargingCostInr: estimatedCost,
                RouteSource: entry.Candidate.RouteSource,
                IsRouteFallback: entry.Candidate.IsRouteFallback,
                ScoreBreakdown: entry.Breakdown);
        }).ToList();

        var message = responses.Count == 0
            ? $"No verified hosts are reachable within your current {directCalc.ReachableKm} km range (keeping 10% battery reserve). Try charging before departure or widening your filters."
            : $"Showing {responses.Count} reachable verified host{(responses.Count == 1 ? "" : "s")} ranked by detour, charger speed, price, rating, and availability.";

        return Ok(new RankHostsResponse(
            directRoute,
            directCalc,
            directCalc.ReachableKm,
            TotalVerifiedHostsChecked: verifiedHosts.Count,
            UnreachableCount: totalUnreachable,
            Message: message,
            RankedHosts: responses));
    }
}
