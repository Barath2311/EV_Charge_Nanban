using System.Security.Cryptography;
using ChargeNanban.Api.Entities;

namespace ChargeNanban.Api.Services;

/// <summary>
/// Protects home-host privacy before a booking is confirmed.
/// Uses a deterministic offset seeded by the listing Id so repeated refreshes do not leak
/// the true location through averaging.
/// </summary>
public static class PrivacyHelper
{
    private const double ApproxOffsetMinMeters = 180.0;
    private const double ApproxOffsetMaxMeters = 280.0;
    private const double MetersPerDegreeLat = 111_320.0;

    public static (double Latitude, double Longitude, string DisplayAddress, bool IsApproximate)
        MaskListingLocation(HostListing listing)
    {
        var (latitude, longitude) = GeoPointHelper.ToLatLon(listing.Location);

        if (listing.HostType != HostTypes.Home)
        {
            return (latitude, longitude, listing.AddressLine, false);
        }

        // Derive deterministic angle & distance from SHA-256 of listing.Id.
        var hash = SHA256.HashData(listing.Id.ToByteArray());
        var angleFraction = BitConverter.ToUInt32(hash, 0) / (double)uint.MaxValue;
        var distFraction = BitConverter.ToUInt32(hash, 4) / (double)uint.MaxValue;

        var angleRad = angleFraction * 2.0 * Math.PI;
        var distanceMeters = ApproxOffsetMinMeters +
            distFraction * (ApproxOffsetMaxMeters - ApproxOffsetMinMeters);

        var deltaLat = (distanceMeters * Math.Sin(angleRad)) / MetersPerDegreeLat;
        var cosLat = Math.Max(0.1, Math.Cos(latitude * Math.PI / 180.0));
        var deltaLon = (distanceMeters * Math.Cos(angleRad)) / (MetersPerDegreeLat * cosLat);

        var displayAddress = $"Approximate area, {listing.City} (exact address shared after booking)";
        return (
            Math.Round(latitude + deltaLat, 6),
            Math.Round(longitude + deltaLon, 6),
            displayAddress,
            true);
    }
}
