using System.ComponentModel.DataAnnotations;
using ChargeNanban.Api.Services;

namespace ChargeNanban.Api.DTOs;

public record RankHostsRequest(
    [Range(1, 300)] double BatteryCapacityKwh,
    [Range(0, 100)] double CurrentPercent,
    [Range(0.5, 30)] double EfficiencyKmPerKwh,
    [Range(-90, 90)] double OriginLat,
    [Range(-180, 180)] double OriginLon,
    [Range(-90, 90)] double DestLat,
    [Range(-180, 180)] double DestLon,
    string? PlugType = null,
    bool OpenNowOnly = false,
    DateTimeOffset? RequestedAtUtc = null);

public record RankedHostResponse(
    int Rank,
    Guid HostId,
    string Title,
    string HostType,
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
    bool IsAvailable,
    decimal AvgRating,
    int RatingCount,
    double DistanceFromOriginKm,
    double DetourKm,
    double NeededKwhWithDetour,
    double ShortfallKwhWithDetour,
    int EstimatedChargingMinutes,
    decimal EstimatedChargingCostInr,
    string RouteSource,
    bool IsRouteFallback,
    HostScoreBreakdown ScoreBreakdown);

public record RankHostsResponse(
    RouteResult DirectRoute,
    RangeCalculationResult DirectCalculation,
    double ReachableKm,
    int TotalVerifiedHostsChecked,
    int UnreachableCount,
    string Message,
    IReadOnlyList<RankedHostResponse> RankedHosts);

public record MlCompareRequest(
    [Range(1, 300)] double BatteryCapacityKwh,
    [Range(0, 100)] double CurrentPercent,
    [Range(0.5, 30)] double EfficiencyKmPerKwh,
    [Range(1, 1000)] double DistanceKm,
    [Range(10, 160)] double AvgSpeedKmh = 65,
    [Range(0, 5000)] double ElevationGainM = 0,
    [Range(-20, 55)] double AmbientTempC = 30,
    bool AcOn = true,
    [Range(0, 1000)] double ExtraPayloadKg = 100);

public record MlCompareResponse(
    bool MlAvailable,
    string Message,
    RangeCalculationResult RuleBased,
    MlPredictResponsePayload? MlPrediction);
