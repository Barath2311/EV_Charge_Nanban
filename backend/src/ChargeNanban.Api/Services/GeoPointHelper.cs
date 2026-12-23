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
}
