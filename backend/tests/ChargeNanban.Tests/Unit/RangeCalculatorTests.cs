using ChargeNanban.Api.Services;

namespace ChargeNanban.Tests.Unit;

public class RangeCalculatorTests
{
    [Fact]
    public void Calculate_WhenBatteryIsEnoughWithReserve_ReturnsZeroShortfall()
    {
        // Battery: 40 kWh, 80% = 32 kWh, reserve = 4 kWh
        // Distance: 130 km at 6.5 km/kWh -> 20 kWh + 4 kWh reserve = 24 kWh needed
        var result = RangeCalculator.Calculate(new RangeCalculationInput(
            BatteryCapacityKwh: 40,
            CurrentPercent: 80,
            EfficiencyKmPerKwh: 6.5,
            DistanceKm: 130,
            ChargerKw: 7.4));

        Assert.Equal(32, result.AvailableKwh);
        Assert.Equal(4, result.ReserveKwh);
        Assert.Equal(182, result.ReachableKm); // (32 - 4) * 6.5
        Assert.Equal(24, result.NeededKwh);
        Assert.Equal(0, result.ShortfallKwh);
        Assert.True(result.CanReachDestination);
        Assert.False(result.RequiresMultipleStops);
        Assert.Equal(0, result.EstimatedChargingMinutes);
    }

    [Fact]
    public void Calculate_WhenShortfallExists_ComputesChargingTimeWith90PercentFactor()
    {
        // Battery: 40 kWh, 40% = 16 kWh, reserve = 4 kWh
        // Distance: 130 km + 13 km detour = 143 km / 6.5 = 22 kWh + 4 reserve = 26 kWh needed
        // Shortfall: 26 - 16 = 10 kWh
        // Charging time at 10 kW: 10 / (10 * 0.9) = 1.111... hr -> 67 min
        var result = RangeCalculator.Calculate(new RangeCalculationInput(
            BatteryCapacityKwh: 40,
            CurrentPercent: 40,
            EfficiencyKmPerKwh: 6.5,
            DistanceKm: 130,
            DetourKm: 13,
            ChargerKw: 10));

        Assert.Equal(143, result.TotalDistanceKm);
        Assert.Equal(26, result.NeededKwh);
        Assert.Equal(10, result.ShortfallKwh);
        Assert.False(result.CanReachDestination);
        Assert.False(result.RequiresMultipleStops);
        Assert.Equal(1.11, result.EstimatedChargingHours);
        Assert.Equal(67, result.EstimatedChargingMinutes);
    }

    [Fact]
    public void Calculate_WhenBelowReserveAndZeroDistance_ReachableKmIsZeroAndShortfallRestoresReserve()
    {
        var result = RangeCalculator.Calculate(new RangeCalculationInput(
            BatteryCapacityKwh: 50,
            CurrentPercent: 6, // 3 kWh < 5 kWh reserve
            EfficiencyKmPerKwh: 6,
            DistanceKm: 0));

        Assert.Equal(3, result.AvailableKwh);
        Assert.Equal(5, result.ReserveKwh);
        Assert.Equal(0, result.ReachableKm); // Clamped to 0, never negative
        Assert.Equal(2, result.ShortfallKwh);
        Assert.False(result.CanReachDestination);
    }

    [Fact]
    public void Calculate_WhenNeededExceedsFullBattery_FlagsMultipleStopsRequired()
    {
        // Battery: 40 kWh, Distance: 325 km at 6.5 km/kWh = 50 kWh + 4 kWh reserve = 54 kWh > 40 kWh
        var result = RangeCalculator.Calculate(new RangeCalculationInput(
            BatteryCapacityKwh: 40,
            CurrentPercent: 100,
            EfficiencyKmPerKwh: 6.5,
            DistanceKm: 325));

        Assert.Equal(54, result.NeededKwh);
        Assert.Equal(14, result.ShortfallKwh);
        Assert.False(result.CanReachDestination);
        Assert.True(result.RequiresMultipleStops);
    }

    [Theory]
    [InlineData(0, 50, 6, 100, 0, 7.4)]
    [InlineData(40, -1, 6, 100, 0, 7.4)]
    [InlineData(40, 101, 6, 100, 0, 7.4)]
    [InlineData(40, 50, 0, 100, 0, 7.4)]
    [InlineData(40, 50, 6, -5, 0, 7.4)]
    [InlineData(40, 50, 6, 100, -1, 7.4)]
    [InlineData(40, 50, 6, 100, 0, 0)]
    public void Calculate_RejectsInvalidInputs(
        double capacity,
        double percent,
        double efficiency,
        double distance,
        double detour,
        double chargerKw)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RangeCalculator.Calculate(new RangeCalculationInput(
                capacity, percent, efficiency, distance, detour, chargerKw)));
    }
}
