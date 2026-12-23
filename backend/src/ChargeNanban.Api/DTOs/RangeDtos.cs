using System.ComponentModel.DataAnnotations;
using ChargeNanban.Api.Services;

namespace ChargeNanban.Api.DTOs;

public record RangeCheckRequest(
    [Range(1, 300)] double BatteryCapacityKwh,
    [Range(0, 100)] double CurrentPercent,
    [Range(0.5, 30)] double EfficiencyKmPerKwh,
    [Range(-90, 90)] double OriginLat,
    [Range(-180, 180)] double OriginLon,
    [Range(-90, 90)] double DestLat,
    [Range(-180, 180)] double DestLon,
    [Range(0, 500)] double DetourKm = 0,
    [Range(0.1, 500)] double? ChargerKw = null);

public record RangeCheckResponse(
    RouteResult Route,
    RangeCalculationResult Calculation);
