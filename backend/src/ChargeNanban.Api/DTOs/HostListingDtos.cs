using System.ComponentModel.DataAnnotations;
using ChargeNanban.Api.Entities;
using ChargeNanban.Api.Services;

namespace ChargeNanban.Api.DTOs;

public record UpsertHostListingRequest(
    [Required, StringLength(120, MinimumLength = 3)] string Title,
    [Required] string HostType,
    [StringLength(1000)] string? Description,
    [Required, StringLength(300, MinimumLength = 5)] string AddressLine,
    [Required, StringLength(100, MinimumLength = 2)] string City,
    [Range(-90, 90)] double Latitude,
    [Range(-180, 180)] double Longitude,
    [Range(0.1, 500)] decimal ChargerKw,
    [Required] string PlugType,
    [Range(0, 500)] decimal PricePerKwh,
    bool Is24Hours,
    string? OpenTime,
    string? CloseTime,
    string? Timezone);

public record ToggleListingStatusRequest(bool IsActive);

public record HostListingResponse(
    Guid Id,
    Guid OwnerId,
    string Title,
    string HostType,
    string? Description,
    string AddressLine,
    string City,
    double Latitude,
    double Longitude,
    decimal ChargerKw,
    string PlugType,
    decimal PricePerKwh,
    bool Is24Hours,
    string? OpenTime,
    string? CloseTime,
    string Timezone,
    bool IsActive,
    string VerificationStatus,
    DateTimeOffset? VerifiedAt,
    string? RejectionReason,
    decimal AvgRating,
    int RatingCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static HostListingResponse FromEntity(HostListing listing)
    {
        var (latitude, longitude) = GeoPointHelper.ToLatLon(listing.Location);

        return new HostListingResponse(
            listing.Id,
            listing.OwnerId,
            listing.Title,
            listing.HostType,
            listing.Description,
            listing.AddressLine,
            listing.City,
            latitude,
            longitude,
            listing.ChargerKw,
            listing.PlugType,
            listing.PricePerKwh,
            listing.Is24Hours,
            listing.OpenTime?.ToString("HH:mm"),
            listing.CloseTime?.ToString("HH:mm"),
            listing.Timezone,
            listing.IsActive,
            listing.VerificationStatus,
            listing.VerifiedAt,
            listing.RejectionReason,
            listing.AvgRating,
            listing.RatingCount,
            listing.CreatedAt,
            listing.UpdatedAt);
    }
}
