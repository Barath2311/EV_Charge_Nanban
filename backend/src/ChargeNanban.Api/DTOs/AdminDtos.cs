using System.ComponentModel.DataAnnotations;
using ChargeNanban.Api.Entities;
using ChargeNanban.Api.Services;

namespace ChargeNanban.Api.DTOs;

public record RejectHostListingRequest(
    [Required, StringLength(500, MinimumLength = 5)] string Reason);

public record AdminHostSummaryResponse(
    int Pending,
    int Verified,
    int Rejected,
    int Total);

public record AdminHostListingResponse(
    Guid Id,
    Guid OwnerId,
    string OwnerName,
    string OwnerEmail,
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
    Guid? VerifiedBy,
    DateTimeOffset? VerifiedAt,
    string? RejectionReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static AdminHostListingResponse FromEntity(HostListing listing)
    {
        var (latitude, longitude) = GeoPointHelper.ToLatLon(listing.Location);

        return new AdminHostListingResponse(
            listing.Id,
            listing.OwnerId,
            listing.Owner?.FullName ?? "Unknown",
            listing.Owner?.Email ?? "Unknown",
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
            listing.VerifiedBy,
            listing.VerifiedAt,
            listing.RejectionReason,
            listing.CreatedAt,
            listing.UpdatedAt);
    }
}
