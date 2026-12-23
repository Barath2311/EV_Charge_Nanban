using System.ComponentModel.DataAnnotations;
using ChargeNanban.Api.Entities;
using ChargeNanban.Api.Services;

namespace ChargeNanban.Api.DTOs;

public record CreateBookingRequest(
    [Required] Guid HostListingId,
    [Required] DateTimeOffset StartTime,
    [Required] DateTimeOffset EndTime,
    [Range(0, 300)] decimal EstimatedKwh = 10m);

public record BusySlotResponse(
    DateTimeOffset StartTime,
    DateTimeOffset EndTime,
    string Status);

public record BookingResponse(
    Guid Id,
    Guid DriverId,
    string DriverName,
    Guid HostListingId,
    string HostTitle,
    string HostType,
    string DisplayAddress,
    string City,
    double Latitude,
    double Longitude,
    bool AddressRevealed,
    decimal ChargerKw,
    string PlugType,
    DateTimeOffset StartTime,
    DateTimeOffset EndTime,
    string Status,
    decimal PricePerKwhSnapshot,
    decimal EstimatedKwh,
    decimal EstimatedCost,
    bool HasOtp,
    DateTimeOffset? OtpExpiresAt,
    DateTimeOffset? OtpVerifiedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static BookingResponse FromEntity(Booking booking, bool revealExactAddress)
    {
        var host = booking.HostListing!;
        double lat;
        double lon;
        string address;

        if (revealExactAddress || host.HostType != HostTypes.Home)
        {
            (lat, lon) = GeoPointHelper.ToLatLon(host.Location);
            address = host.AddressLine;
        }
        else
        {
            (lat, lon, address, _) = PrivacyHelper.MaskListingLocation(host);
        }

        return new BookingResponse(
            booking.Id,
            booking.DriverId,
            booking.Driver?.FullName ?? "Driver",
            booking.HostListingId,
            host.Title,
            host.HostType,
            address,
            host.City,
            lat,
            lon,
            AddressRevealed: revealExactAddress || host.HostType != HostTypes.Home,
            host.ChargerKw,
            host.PlugType,
            booking.StartTime,
            booking.EndTime,
            booking.Status,
            booking.PricePerKwhSnapshot,
            booking.EstimatedKwh,
            booking.EstimatedCost,
            HasOtp: booking.OtpHash is not null,
            booking.OtpExpiresAt,
            booking.OtpVerifiedAt,
            booking.CreatedAt,
            booking.UpdatedAt);
    }
}
