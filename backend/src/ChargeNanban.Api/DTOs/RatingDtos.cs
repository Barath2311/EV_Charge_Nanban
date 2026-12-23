using System.ComponentModel.DataAnnotations;
using ChargeNanban.Api.Entities;

namespace ChargeNanban.Api.DTOs;

public record CreateRatingRequest(
    [Required] Guid BookingId,
    [Range(1, 5)] short Score,
    [StringLength(1000)] string? Comment);

public record RatingResponse(
    Guid Id,
    Guid BookingId,
    Guid HostListingId,
    string DriverName,
    short Score,
    string? Comment,
    DateTimeOffset CreatedAt)
{
    public static RatingResponse FromEntity(Rating rating) =>
        new(
            rating.Id,
            rating.BookingId,
            rating.HostListingId,
            rating.Driver?.FullName ?? "Driver",
            rating.Score,
            rating.Comment,
            rating.CreatedAt);
}
