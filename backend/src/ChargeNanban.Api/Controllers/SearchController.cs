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
[Route("api/search")]
public class SearchController(AppDbContext dbContext) : ControllerBase
{
    [HttpGet("hosts")]
    public async Task<IActionResult> SearchHosts(
        [FromQuery] double? lat = null,
        [FromQuery] double? lon = null,
        [FromQuery] double radiusKm = 25,
        [FromQuery] string? hostType = null,
        [FromQuery] string? plugType = null,
        [FromQuery] decimal? minKw = null,
        [FromQuery] decimal? maxPrice = null,
        [FromQuery] bool openNow = false,
        CancellationToken cancellationToken = default)
    {
        if (lat.HasValue != lon.HasValue)
        {
            return BadRequest(new { message = "Provide both lat and lon together, or omit both." });
        }

        if (lat is < -90 or > 90 || lon is < -180 or > 180)
        {
            return BadRequest(new { message = "Coordinates out of range." });
        }

        if (radiusKm is < 1 or > 500)
        {
            return BadRequest(new { message = "radiusKm must be between 1 and 500." });
        }

        string? normalizedHostType = null;
        if (!string.IsNullOrWhiteSpace(hostType))
        {
            normalizedHostType = hostType.Trim().ToLowerInvariant();
            if (!HostTypes.All.Contains(normalizedHostType))
            {
                return BadRequest(new { message = $"Invalid hostType. Allowed: {string.Join(", ", HostTypes.All)}." });
            }
        }

        string? normalizedPlugType = null;
        if (!string.IsNullOrWhiteSpace(plugType))
        {
            normalizedPlugType = plugType.Trim().ToLowerInvariant();
            if (!PlugTypes.All.Contains(normalizedPlugType))
            {
                return BadRequest(new { message = $"Invalid plugType. Allowed: {string.Join(", ", PlugTypes.All)}." });
            }
        }

        if (minKw is < 0 || maxPrice is < 0)
        {
            return BadRequest(new { message = "minKw and maxPrice must be non-negative." });
        }

        var query = dbContext.HostListings
            .AsNoTracking()
            .Where(h => h.VerificationStatus == VerificationStatuses.Verified && h.IsActive);

        if (normalizedHostType is not null)
        {
            query = query.Where(h => h.HostType == normalizedHostType);
        }

        if (normalizedPlugType is not null)
        {
            query = query.Where(h => h.PlugType == normalizedPlugType);
        }

        if (minKw.HasValue)
        {
            query = query.Where(h => h.ChargerKw >= minKw.Value);
        }

        if (maxPrice.HasValue)
        {
            query = query.Where(h => h.PricePerKwh <= maxPrice.Value);
        }

        // Use PostGIS geography ST_DWithin (meters) backed by the GiST index when running on PostgreSQL.
        var usePostGis = lat.HasValue && lon.HasValue && dbContext.Database.IsNpgsql();
        if (usePostGis)
        {
            var center = GeoPointHelper.FromLatLon(lat!.Value, lon!.Value);
            var radiusMeters = radiusKm * 1000.0;
            query = query.Where(h => h.Location.IsWithinDistance(center, radiusMeters));
        }

        var listings = await query.ToListAsync(cancellationToken);
        var nowUtc = DateTimeOffset.UtcNow;

        var results = new List<PublicHostListingResponse>(listings.Count);
        foreach (var listing in listings)
        {
            var isOpen = AvailabilityHelper.IsOpenAt(listing, nowUtc);
            if (openNow && !isOpen)
            {
                continue;
            }

            var (trueLat, trueLon) = GeoPointHelper.ToLatLon(listing.Location);
            double? distanceKm = null;

            if (lat.HasValue && lon.HasValue)
            {
                var computed = GeoPointHelper.HaversineDistanceKm(lat.Value, lon.Value, trueLat, trueLon);
                if (!usePostGis && computed > radiusKm)
                {
                    continue;
                }

                distanceKm = Math.Round(computed, 2);
            }

            var (maskedLat, maskedLon, displayAddress, isApproximate) =
                PrivacyHelper.MaskListingLocation(listing);

            results.Add(new PublicHostListingResponse(
                listing.Id,
                listing.Title,
                listing.HostType,
                listing.Description,
                displayAddress,
                listing.City,
                maskedLat,
                maskedLon,
                isApproximate,
                listing.ChargerKw,
                listing.PlugType,
                listing.PricePerKwh,
                listing.Is24Hours,
                listing.OpenTime?.ToString("HH:mm"),
                listing.CloseTime?.ToString("HH:mm"),
                listing.Timezone,
                isOpen,
                distanceKm,
                listing.AvgRating,
                listing.RatingCount));
        }

        var ordered = lat.HasValue
            ? results.OrderBy(r => r.DistanceKm).ThenByDescending(r => r.AvgRating)
            : results.OrderByDescending(r => r.AvgRating).ThenBy(r => r.PricePerKwh);

        return Ok(ordered.ToList());
    }
}
