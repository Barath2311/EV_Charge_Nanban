namespace ChargeNanban.Api.Services;

public record HostRankingCandidate(
    Guid HostId,
    string Title,
    string HostType,
    double DistanceFromOriginKm,
    double DetourKm,
    string RouteSource,
    bool IsRouteFallback,
    double ChargerKw,
    double PricePerKwh,
    double AvgRating,
    int RatingCount,
    bool IsAvailable);

public record HostScoreBreakdown(
    double DetourScore,
    double SpeedScore,
    double PriceScore,
    double RatingScore,
    double AvailabilityScore,
    double TotalScore);

public record RankedHostEntry(
    int Rank,
    HostRankingCandidate Candidate,
    HostScoreBreakdown Breakdown,
    bool IsReachable);

public record HostRankingWeights(
    double Detour = 0.30,
    double Speed = 0.25,
    double Price = 0.20,
    double Rating = 0.15,
    double Availability = 0.10)
{
    public static HostRankingWeights Default { get; } = new();
}

/// <summary>
/// Filters hosts strictly by reachability (distanceFromOrigin <= reachableKm) and ranks them
/// using min-max normalization across detour, charger speed, price, rating (with neutral prior),
/// and availability. Pure & deterministic so it is straightforward to test and explain.
/// </summary>
public static class HostRanker
{
    public const double NewHostNeutralRating = 3.5;
    public const double MaxRating = 5.0;

    public static (IReadOnlyList<RankedHostEntry> Ranked, int UnreachableCount) FilterAndRank(
        IEnumerable<HostRankingCandidate> candidates,
        double reachableKm,
        HostRankingWeights? weights = null)
    {
        var w = weights ?? HostRankingWeights.Default;
        var all = candidates.ToList();

        var reachable = all
            .Where(c => c.DistanceFromOriginKm <= reachableKm + 1e-6)
            .ToList();

        var unreachableCount = all.Count - reachable.Count;
        if (reachable.Count == 0)
        {
            return ([], unreachableCount);
        }

        var minDetour = reachable.Min(c => c.DetourKm);
        var maxDetour = reachable.Max(c => c.DetourKm);

        var minSpeed = reachable.Min(c => c.ChargerKw);
        var maxSpeed = reachable.Max(c => c.ChargerKw);

        var minPrice = reachable.Min(c => c.PricePerKwh);
        var maxPrice = reachable.Max(c => c.PricePerKwh);

        var effectiveRatings = reachable.ToDictionary(
            c => c.HostId,
            c => c.RatingCount > 0 ? Math.Clamp(c.AvgRating, 0.0, MaxRating) : NewHostNeutralRating);

        var scored = reachable.Select(candidate =>
        {
            var detourScore = NormalizeLowerIsBetter(candidate.DetourKm, minDetour, maxDetour);
            var speedScore = NormalizeHigherIsBetter(candidate.ChargerKw, minSpeed, maxSpeed);
            var priceScore = NormalizeLowerIsBetter(candidate.PricePerKwh, minPrice, maxPrice);
            var ratingScore = effectiveRatings[candidate.HostId] / MaxRating;
            var availabilityScore = candidate.IsAvailable ? 1.0 : 0.0;

            var weightedSum =
                detourScore * w.Detour +
                speedScore * w.Speed +
                priceScore * w.Price +
                ratingScore * w.Rating +
                availabilityScore * w.Availability;

            var weightTotal = w.Detour + w.Speed + w.Price + w.Rating + w.Availability;
            var normalizedTotal = weightTotal > 0 ? (weightedSum / weightTotal) * 100.0 : 0.0;

            var breakdown = new HostScoreBreakdown(
                DetourScore: Math.Round(detourScore, 3),
                SpeedScore: Math.Round(speedScore, 3),
                PriceScore: Math.Round(priceScore, 3),
                RatingScore: Math.Round(ratingScore, 3),
                AvailabilityScore: Math.Round(availabilityScore, 3),
                TotalScore: Math.Round(normalizedTotal, 1));

            return (Candidate: candidate, Breakdown: breakdown);
        })
        .OrderByDescending(x => x.Breakdown.TotalScore)
        .ThenBy(x => x.Candidate.DetourKm)
        .ThenBy(x => x.Candidate.PricePerKwh)
        .ToList();

        var ranked = scored
            .Select((item, index) => new RankedHostEntry(
                Rank: index + 1,
                Candidate: item.Candidate,
                Breakdown: item.Breakdown,
                IsReachable: true))
            .ToList();

        return (ranked, unreachableCount);
    }

    private static double NormalizeHigherIsBetter(double value, double min, double max) =>
        Math.Abs(max - min) < 1e-9 ? 1.0 : Math.Clamp((value - min) / (max - min), 0.0, 1.0);

    private static double NormalizeLowerIsBetter(double value, double min, double max) =>
        Math.Abs(max - min) < 1e-9 ? 1.0 : Math.Clamp(1.0 - (value - min) / (max - min), 0.0, 1.0);
}
