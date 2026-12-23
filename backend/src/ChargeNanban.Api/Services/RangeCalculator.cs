namespace ChargeNanban.Api.Services;

public record RangeCalculationInput(
    double BatteryCapacityKwh,
    double CurrentPercent,
    double EfficiencyKmPerKwh,
    double DistanceKm,
    double DetourKm = 0,
    double? ChargerKw = null);

public record RangeCalculationResult(
    double BatteryCapacityKwh,
    double CurrentPercent,
    double EfficiencyKmPerKwh,
    double DistanceKm,
    double DetourKm,
    double TotalDistanceKm,
    double AvailableKwh,
    double ReserveKwh,
    double ReachableKm,
    double NeededKwh,
    double ShortfallKwh,
    bool CanReachDestination,
    bool RequiresMultipleStops,
    double? ChargerKw,
    double? EstimatedChargingHours,
    int? EstimatedChargingMinutes,
    string ChargingTimeNote);

/// <summary>
/// Pure, deterministic range and charging-time calculator.
/// Matches the exact approved formulas in PROJECT.md.
/// </summary>
public static class RangeCalculator
{
    public const double ReserveRatio = 0.10;
    public const double ChargingEfficiencyFactor = 0.90;

    public static RangeCalculationResult Calculate(RangeCalculationInput input)
    {
        if (input.BatteryCapacityKwh <= 0)
            throw new ArgumentOutOfRangeException(nameof(input.BatteryCapacityKwh), "Battery capacity must be > 0.");
        if (input.CurrentPercent is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(input.CurrentPercent), "Current % must be between 0 and 100.");
        if (input.EfficiencyKmPerKwh <= 0)
            throw new ArgumentOutOfRangeException(nameof(input.EfficiencyKmPerKwh), "Efficiency (km/kWh) must be > 0.");
        if (input.DistanceKm < 0)
            throw new ArgumentOutOfRangeException(nameof(input.DistanceKm), "Distance cannot be negative.");
        if (input.DetourKm < 0)
            throw new ArgumentOutOfRangeException(nameof(input.DetourKm), "Detour cannot be negative.");
        if (input.ChargerKw is <= 0)
            throw new ArgumentOutOfRangeException(nameof(input.ChargerKw), "Charger kW must be > 0 when provided.");

        var availableKwh = input.BatteryCapacityKwh * (input.CurrentPercent / 100.0);
        var reserveKwh = input.BatteryCapacityKwh * ReserveRatio;
        var reachableKm = Math.Max(0.0, (availableKwh - reserveKwh) * input.EfficiencyKmPerKwh);

        var totalDistanceKm = input.DistanceKm + input.DetourKm;
        var neededKwh = (totalDistanceKm / input.EfficiencyKmPerKwh) + reserveKwh;
        var shortfallKwh = Math.Max(0.0, neededKwh - availableKwh);

        var canReach = shortfallKwh <= 1e-6;
        var requiresMultipleStops = neededKwh > input.BatteryCapacityKwh + 1e-6;

        double? estimatedHours = null;
        int? estimatedMinutes = null;
        if (input.ChargerKw.HasValue)
        {
            if (canReach)
            {
                estimatedHours = 0;
                estimatedMinutes = 0;
            }
            else
            {
                var rawHours = shortfallKwh / (input.ChargerKw.Value * ChargingEfficiencyFactor);
                estimatedHours = Math.Round(rawHours, 2);
                estimatedMinutes = (int)Math.Ceiling(rawHours * 60.0);
            }
        }

        return new RangeCalculationResult(
            BatteryCapacityKwh: Math.Round(input.BatteryCapacityKwh, 2),
            CurrentPercent: Math.Round(input.CurrentPercent, 2),
            EfficiencyKmPerKwh: Math.Round(input.EfficiencyKmPerKwh, 2),
            DistanceKm: Math.Round(input.DistanceKm, 2),
            DetourKm: Math.Round(input.DetourKm, 2),
            TotalDistanceKm: Math.Round(totalDistanceKm, 2),
            AvailableKwh: Math.Round(availableKwh, 2),
            ReserveKwh: Math.Round(reserveKwh, 2),
            ReachableKm: Math.Round(reachableKm, 2),
            NeededKwh: Math.Round(neededKwh, 2),
            ShortfallKwh: Math.Round(shortfallKwh, 2),
            CanReachDestination: canReach,
            RequiresMultipleStops: requiresMultipleStops,
            ChargerKw: input.ChargerKw.HasValue ? Math.Round(input.ChargerKw.Value, 2) : null,
            EstimatedChargingHours: estimatedHours,
            EstimatedChargingMinutes: estimatedMinutes,
            ChargingTimeNote: "Estimated using shortfall / (charger_kW * 0.9), assuming constant charging rate.");
    }
}
