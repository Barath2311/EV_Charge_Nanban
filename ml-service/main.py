"""
Optional ChargeNanban ML microservice (FastAPI).
Predicts EV trip energy consumption using a model trained strictly on SIMULATED data.
"""

import json
from pathlib import Path
from typing import Optional

import joblib
import pandas as pd
from fastapi import FastAPI, HTTPException
from pydantic import BaseModel, Field

from generate_simulated_data import DATA_SOURCE_LABEL
from train import FEATURE_COLUMNS, METADATA_PATH, MODEL_PATH

app = FastAPI(
    title="ChargeNanban ML Range Service (SIMULATED DATA)",
    description=(
        "Predicts EV trip energy consumption using a RandomForestRegressor trained ONLY "
        "on SIMULATED synthetic data. Intended for comparison alongside the rule-based calculator."
    ),
    version="1.0.0",
)

_model = None
_metadata: dict = {}


def load_artifacts() -> None:
    global _model, _metadata
    if MODEL_PATH.exists():
        _model = joblib.load(MODEL_PATH)
    if METADATA_PATH.exists():
        _metadata = json.loads(METADATA_PATH.read_text(encoding="utf-8"))


load_artifacts()


class PredictEnergyRequest(BaseModel):
    distance_km: float = Field(..., gt=0, le=1000)
    base_efficiency_km_per_kwh: float = Field(..., ge=0.5, le=30)
    avg_speed_kmh: float = Field(65.0, ge=10, le=160)
    elevation_gain_m: float = Field(0.0, ge=0, le=5000)
    ambient_temp_c: float = Field(30.0, ge=-20, le=55)
    ac_on: bool = True
    extra_payload_kg: float = Field(100.0, ge=0, le=1000)
    battery_capacity_kwh: Optional[float] = Field(None, gt=0, le=300)


class PredictEnergyResponse(BaseModel):
    predicted_energy_kwh: float
    needed_kwh_with_reserve: Optional[float]
    data_label: str
    model_version: str
    disclaimer: str


@app.get("/health")
def health() -> dict:
    return {
        "status": "ok" if _model is not None else "model_missing",
        "modelLoaded": _model is not None,
        "dataSource": DATA_SOURCE_LABEL,
        "metadata": _metadata or None,
    }


@app.post("/predict-energy", response_model=PredictEnergyResponse)
def predict_energy(request: PredictEnergyRequest) -> PredictEnergyResponse:
    if _model is None:
        raise HTTPException(
            status_code=503,
            detail="ML model artifact not found. Run `python train.py` first.",
        )

    row = pd.DataFrame(
        [
            {
                "distance_km": request.distance_km,
                "base_efficiency_km_per_kwh": request.base_efficiency_km_per_kwh,
                "avg_speed_kmh": request.avg_speed_kmh,
                "elevation_gain_m": request.elevation_gain_m,
                "ambient_temp_c": request.ambient_temp_c,
                "ac_on": int(request.ac_on),
                "extra_payload_kg": request.extra_payload_kg,
            }
        ],
        columns=FEATURE_COLUMNS,
    )

    predicted = max(0.1, round(float(_model.predict(row)[0]), 2))
    needed_with_reserve = None
    if request.battery_capacity_kwh is not None:
        needed_with_reserve = round(predicted + (request.battery_capacity_kwh * 0.10), 2)

    return PredictEnergyResponse(
        predicted_energy_kwh=predicted,
        needed_kwh_with_reserve=needed_with_reserve,
        data_label=DATA_SOURCE_LABEL,
        model_version=_metadata.get("model_version", "rf-simulated-v1"),
        disclaimer=(
            "Estimate comes from a model trained strictly on SIMULATED synthetic data, "
            "not real-world EV driving telemetry."
        ),
    )
