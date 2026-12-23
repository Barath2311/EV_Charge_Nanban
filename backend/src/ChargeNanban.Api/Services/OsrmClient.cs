using System.Globalization;
using System.Text.Json;
using ChargeNanban.Api.Configuration;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace ChargeNanban.Api.Services;

public record RoutePoint(double Latitude, double Longitude);

public record RouteResult(
    double DistanceKm,
    double DurationMinutes,
    string Source,
    bool IsFallback,
    IReadOnlyList<RoutePoint> Geometry);

public interface IRoutingService
{
    Task<RouteResult> GetRouteAsync(
        double originLat,
        double originLon,
        double destLat,
        double destLon,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Calls the free OSRM driving route API with caching and graceful Haversine fallback.
/// Coordinates are rounded in the cache key to avoid hammering public OSRM.
/// </summary>
public class OsrmClient(
    HttpClient httpClient,
    IMemoryCache cache,
    IOptions<OsrmOptions> options,
    ILogger<OsrmClient> logger) : IRoutingService
{
    private readonly OsrmOptions _options = options.Value;

    public async Task<RouteResult> GetRouteAsync(
        double originLat,
        double originLon,
        double destLat,
        double destLon,
        CancellationToken cancellationToken = default)
    {
        var cacheKey = string.Format(
            CultureInfo.InvariantCulture,
            "osrm_route:{0:F4},{1:F4}->{2:F4},{3:F4}",
            originLat, originLon, destLat, destLon);

        if (cache.TryGetValue<RouteResult>(cacheKey, out var cached) && cached is not null)
        {
            return cached;
        }

        try
        {
            // OSRM expects longitude,latitude order!
            var url = string.Format(
                CultureInfo.InvariantCulture,
                "{0}/route/v1/driving/{1},{2};{3},{4}?overview=full&geometries=geojson",
                _options.BaseUrl.TrimEnd('/'),
                originLon, originLat,
                destLon, destLat);

            using var response = await httpClient.GetAsync(url, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

                var root = doc.RootElement;
                if (root.TryGetProperty("code", out var codeEl) &&
                    codeEl.GetString() == "Ok" &&
                    root.TryGetProperty("routes", out var routes) &&
                    routes.GetArrayLength() > 0)
                {
                    var route = routes[0];
                    var distanceKm = route.GetProperty("distance").GetDouble() / 1000.0;
                    var durationMinutes = route.GetProperty("duration").GetDouble() / 60.0;

                    var points = new List<RoutePoint>();
                    if (route.TryGetProperty("geometry", out var geometry) &&
                        geometry.TryGetProperty("coordinates", out var coords))
                    {
                        foreach (var coord in coords.EnumerateArray())
                        {
                            // GeoJSON returns [longitude, latitude] -> flip to (latitude, longitude) for Leaflet.
                            var lon = coord[0].GetDouble();
                            var lat = coord[1].GetDouble();
                            points.Add(new RoutePoint(lat, lon));
                        }
                    }

                    var result = new RouteResult(
                        Math.Round(distanceKm, 2),
                        Math.Round(durationMinutes, 1),
                        Source: "osrm",
                        IsFallback: false,
                        Geometry: points);

                    cache.Set(cacheKey, result, TimeSpan.FromMinutes(Math.Max(1, _options.CacheMinutes)));
                    return result;
                }
            }
            else
            {
                logger.LogWarning("OSRM returned HTTP {StatusCode}. Falling back to Haversine.", (int)response.StatusCode);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "OSRM request failed. Falling back to straight-line Haversine estimate.");
        }

        // Honest straight-line fallback when OSRM is unreachable or rate-limited.
        var straightKm = GeoPointHelper.HaversineDistanceKm(originLat, originLon, destLat, destLon);
        return new RouteResult(
            DistanceKm: Math.Round(straightKm, 2),
            DurationMinutes: 0,
            Source: "haversine_estimate",
            IsFallback: true,
            Geometry:
            [
                new RoutePoint(originLat, originLon),
                new RoutePoint(destLat, destLon)
            ]);
    }
}
