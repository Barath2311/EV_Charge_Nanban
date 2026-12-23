using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace ChargeNanban.Api.Services;

public record MlPredictRequestPayload(
    [property: JsonPropertyName("distance_km")] double DistanceKm,
    [property: JsonPropertyName("base_efficiency_km_per_kwh")] double BaseEfficiencyKmPerKwh,
    [property: JsonPropertyName("avg_speed_kmh")] double AvgSpeedKmh,
    [property: JsonPropertyName("elevation_gain_m")] double ElevationGainM,
    [property: JsonPropertyName("ambient_temp_c")] double AmbientTempC,
    [property: JsonPropertyName("ac_on")] bool AcOn,
    [property: JsonPropertyName("extra_payload_kg")] double ExtraPayloadKg,
    [property: JsonPropertyName("battery_capacity_kwh")] double BatteryCapacityKwh);

public record MlPredictResponsePayload(
    [property: JsonPropertyName("predicted_energy_kwh")] double PredictedEnergyKwh,
    [property: JsonPropertyName("needed_kwh_with_reserve")] double? NeededKwhWithReserve,
    [property: JsonPropertyName("data_label")] string DataLabel,
    [property: JsonPropertyName("model_version")] string ModelVersion,
    [property: JsonPropertyName("disclaimer")] string Disclaimer);

public interface IMlRangeClient
{
    Task<MlPredictResponsePayload?> PredictAsync(
        MlPredictRequestPayload payload,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Optional HTTP client for the Python FastAPI ML range service (trained ONLY on SIMULATED data).
/// Returns null gracefully if the ML microservice is not running, so the core app never breaks.
/// </summary>
public class MlRangeClient(
    HttpClient httpClient,
    ILogger<MlRangeClient> logger) : IMlRangeClient
{
    public async Task<MlPredictResponsePayload?> PredictAsync(
        MlPredictRequestPayload payload,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                "/predict-energy",
                payload,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("ML range service returned HTTP {StatusCode}.", (int)response.StatusCode);
                return null;
            }

            return await response.Content.ReadFromJsonAsync<MlPredictResponsePayload>(cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or NotSupportedException)
        {
            logger.LogInformation(ex, "Optional ML range service is unreachable.");
            return null;
        }
    }
}
