using NetTopologySuite;
using NetTopologySuite.Geometries;

namespace ChargeNanban.Api.Services;

/// <summary>
/// Single source of truth for converting between (latitude, longitude) used by Leaflet/JSON
/// and (longitude, latitude) expected by PostGIS / NetTopologySuite SRID 4326.
/// </summary>
public static class GeoPointHelper
{
    public const int Wgs84Srid = 4326;
    private static readonly GeometryFactory Factory = NtsGeometryServices.Instance.CreateGeometryFactory(Wgs84Srid);

    public static Point FromLatLon(double latitude, double longitude) =>
        Factory.CreatePoint(new Coordinate(longitude, latitude));

    public static (double Latitude, double Longitude) ToLatLon(Point point) =>
        (point.Y, point.X);

    /// <summary>
    /// Great-circle distance (km) used as a fallback when OSRM is unavailable and for non-PostGIS unit tests.
    /// </summary>
    public static double HaversineDistanceKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double earthRadiusKm = 6371.0;

        var dLat = DegreesToRadians(lat2 - lat1);
        var dLon = DegreesToRadians(lon2 - lon1);

        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(DegreesToRadians(lat1)) * Math.Cos(DegreesToRadians(lat2)) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);

        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return earthRadiusKm * c;
    }

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180.0;
}
