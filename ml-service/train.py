"""
Trains a scikit-learn RandomForestRegressor (compared against a LinearRegression baseline)
on the SIMULATED EV trip dataset.
"""

import json
from datetime import datetime, timezone
from pathlib import Path

import joblib
import numpy as np
import pandas as pd
from sklearn.ensemble import RandomForestRegressor
from sklearn.linear_model import LinearRegression
from sklearn.metrics import mean_absolute_error, mean_squared_error, r2_score
from sklearn.model_selection import train_test_split

from generate_simulated_data import DATA_SOURCE_LABEL, OUTPUT_PATH as DATA_PATH, main as generate_data

FEATURE_COLUMNS = [
    "distance_km",
    "base_efficiency_km_per_kwh",
    "avg_speed_kmh",
    "elevation_gain_m",
    "ambient_temp_c",
    "ac_on",
    "extra_payload_kg",
]
TARGET_COLUMN = "simulated_energy_kwh"

ARTIFACTS_DIR = Path(__file__).parent / "artifacts"
MODEL_PATH = ARTIFACTS_DIR / "range_model.joblib"
METADATA_PATH = ARTIFACTS_DIR / "model_metadata.json"


def evaluate(y_true: np.ndarray, y_pred: np.ndarray) -> dict:
    return {
        "mae_kwh": round(float(mean_absolute_error(y_true, y_pred)), 3),
        "rmse_kwh": round(float(np.sqrt(mean_squared_error(y_true, y_pred))), 3),
        "r2_on_simulated_holdout": round(float(r2_score(y_true, y_pred)), 4),
    }


def main() -> None:
    if not DATA_PATH.exists():
        generate_data()

    df = pd.read_csv(DATA_PATH)
    if not (df["data_source"] == DATA_SOURCE_LABEL).all():
        raise ValueError("Refusing to train: dataset is missing expected SIMULATED_SYNTHETIC label.")

    X = df[FEATURE_COLUMNS]
    y = df[TARGET_COLUMN]

    X_train, X_test, y_train, y_test = train_test_split(
        X, y, test_size=0.2, random_state=42
    )

    # Baseline model for honest comparison.
    baseline = LinearRegression()
    baseline.fit(X_train, y_train)
    baseline_metrics = evaluate(y_test, baseline.predict(X_test))

    # Main non-linear model.
    model = RandomForestRegressor(
        n_estimators=160,
        max_depth=14,
        min_samples_leaf=2,
        random_state=42,
        n_jobs=-1,
    )
    model.fit(X_train, y_train)
    rf_metrics = evaluate(y_test, model.predict(X_test))

    ARTIFACTS_DIR.mkdir(parents=True, exist_ok=True)
    joblib.dump(model, MODEL_PATH)

    metadata = {
        "model_version": "rf-simulated-v1",
        "algorithm": "RandomForestRegressor",
        "data_source": DATA_SOURCE_LABEL,
        "warning": (
            "All metrics below were measured on a holdout split of SIMULATED synthetic data. "
            "They do NOT represent real-world EV driving accuracy."
        ),
        "feature_columns": FEATURE_COLUMNS,
        "num_rows_total": int(len(df)),
        "num_rows_train": int(len(X_train)),
        "num_rows_test": int(len(X_test)),
        "baseline_linear_regression": baseline_metrics,
        "random_forest": rf_metrics,
        "trained_at_utc": datetime.now(timezone.utc).isoformat(),
    }

    METADATA_PATH.write_text(json.dumps(metadata, indent=2), encoding="utf-8")

    print("Training complete (SIMULATED DATA ONLY):")
    print(f"  LinearRegression baseline: {baseline_metrics}")
    print(f"  RandomForestRegressor:     {rf_metrics}")
    print(f"Saved model -> {MODEL_PATH}")
    print(f"Saved metadata -> {METADATA_PATH}")


if __name__ == "__main__":
    main()
