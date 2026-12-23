namespace ChargeNanban.Api.DTOs;

/// <summary>
/// Public driver-facing host listing projection.
/// Never exposes owner email/id or exact home-host address before booking confirmation.
/// </summary>
public record PublicHostListingResponse(
    Guid Id,
    string Title,
    string HostType,
    string? Description,
    string DisplayAddress,
    string City,
    double Latitude,
    double Longitude,
    bool IsApproximateLocation,
    decimal ChargerKw,
    string PlugType,
    decimal PricePerKwh,
    bool Is24Hours,
    string? OpenTime,
    string? CloseTime,
    string Timezone,
    bool IsOpenNow,
    double? DistanceKm,
    decimal AvgRating,
    int RatingCount);
