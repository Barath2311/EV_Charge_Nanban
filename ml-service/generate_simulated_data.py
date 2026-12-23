"""
Generates SIMULATED (synthetic) EV trip energy data for the ChargeNanban ML microservice.

IMPORTANT:
This dataset is 100% SIMULATED using a simplified physics-inspired formula plus noise.
It is NOT real-world EV telemetry and must NEVER be presented as real driving data.
"""

from pathlib import Path
import numpy as np
import pandas as pd

DATA_SOURCE_LABEL = "SIMULATED_SYNTHETIC"
OUTPUT_PATH = Path(__file__).parent / "data" / "simulated_ev_trips.csv"


def generate_dataset(num_rows: int = 2500, seed: int = 42) -> pd.DataFrame:
    rng = np.random.default_rng(seed)

    distance_km = rng.uniform(5.0, 300.0, num_rows)
    base_efficiency = rng.uniform(4.2, 8.8, num_rows)
    avg_speed_kmh = rng.uniform(25.0, 120.0, num_rows)
    elevation_gain_m = rng.uniform(0.0, 1500.0, num_rows)
    ambient_temp_c = rng.uniform(5.0, 45.0, num_rows)
    ac_on = rng.integers(0, 2, num_rows)
    extra_payload_kg = rng.uniform(0.0, 400.0, num_rows)

    # Baseline energy from distance / nominal efficiency.
    base_kwh = distance_km / base_efficiency

    # Simplified aerodynamic penalty above 70 km/h.
    speed_factor = 1.0 + np.maximum(0.0, avg_speed_kmh - 70.0) * 0.0065

    # Simplified gravitational climb energy (assuming ~1,700 kg vehicle mass, ~72% drivetrain eff.).
    mass_kg = 1700.0 + extra_payload_kg
    climb_kwh = (mass_kg * 9.81 * elevation_gain_m) / (3_600_000.0 * 0.72)

    # Payload rolling-resistance penalty (~0.025% extra per kg).
    payload_factor = 1.0 + extra_payload_kg * 0.00025

    # Battery temperature penalty away from ~22 C (cold hurts more than moderate heat).
    cold_penalty = np.maximum(0.0, 22.0 - ambient_temp_c) * 0.009
    heat_penalty = np.maximum(0.0, ambient_temp_c - 30.0) * 0.004
    temp_factor = 1.0 + cold_penalty + heat_penalty

    # Approximate cabin A/C / heater load (~1.2 kW average when enabled, scaled by trip time).
    trip_hours = distance_km / avg_speed_kmh
    hvac_kwh = ac_on * 1.2 * trip_hours

    # Combine terms and add ~3% relative noise so the dataset isn't trivially noiseless.
    true_kwh = base_kwh * speed_factor * payload_factor * temp_factor + climb_kwh + hvac_kwh
    noise = rng.normal(loc=0.0, scale=0.03 * true_kwh)
    simulated_energy_kwh = np.maximum(0.2, true_kwh + noise)

    return pd.DataFrame(
        {
            "data_source": DATA_SOURCE_LABEL,
            "distance_km": np.round(distance_km, 2),
            "base_efficiency_km_per_kwh": np.round(base_efficiency, 2),
            "avg_speed_kmh": np.round(avg_speed_kmh, 1),
            "elevation_gain_m": np.round(elevation_gain_m, 1),
            "ambient_temp_c": np.round(ambient_temp_c, 1),
            "ac_on": ac_on.astype(int),
            "extra_payload_kg": np.round(extra_payload_kg, 1),
            "simulated_energy_kwh": np.round(simulated_energy_kwh, 3),
        }
    )


def main() -> None:
    df = generate_dataset()
    OUTPUT_PATH.parent.mkdir(parents=True, exist_ok=True)
    df.to_csv(OUTPUT_PATH, index=False)
    print(f"Generated {len(df)} SIMULATED rows at {OUTPUT_PATH}")


if __name__ == "__main__":
    main()
