import { useState } from 'react';
import { apiFetch } from '../api/client.js';

export default function MlComparePanel({
  batteryCapacityKwh,
  currentPercent,
  efficiencyKmPerKwh,
  distanceKm,
}) {
  const [avgSpeedKmh, setAvgSpeedKmh] = useState('80');
  const [elevationGainM, setElevationGainM] = useState('250');
  const [ambientTempC, setAmbientTempC] = useState('34');
  const [extraPayloadKg, setExtraPayloadKg] = useState('150');
  const [acOn, setAcOn] = useState(true);

  const [comparison, setComparison] = useState(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');

  async function handleCompare(event) {
    event.preventDefault();
    setLoading(true);
    setError('');
    try {
      const data = await apiFetch('/api/range/compare-ml', {
        method: 'POST',
        body: JSON.stringify({
          batteryCapacityKwh: Number(batteryCapacityKwh),
          currentPercent: Number(currentPercent),
          efficiencyKmPerKwh: Number(efficiencyKmPerKwh),
          distanceKm: Number(distanceKm),
          avgSpeedKmh: Number(avgSpeedKmh),
          elevationGainM: Number(elevationGainM),
          ambientTempC: Number(ambientTempC),
          acOn,
          extraPayloadKg: Number(extraPayloadKg),
        }),
      });
      setComparison(data);
    } catch (err) {
      setError(err.message || 'ML comparison failed.');
    } finally {
      setLoading(false);
    }
  }

  return (
    <section className="card-wide" style={{ marginTop: '1.25rem' }}>
      <div className="listing-top">
        <div>
          <span className="status-pill status-pending">Optional Phase 10 • SIMULATED DATA</span>
          <h2 style={{ marginTop: '0.45rem' }}>Compare Rule-Based vs ML Range Model</h2>
          <p className="subtitle" style={{ marginBottom: '1rem' }}>
            The Python FastAPI ML model accounts for speed, elevation, temperature, A/C, and payload.
            <strong> All training data is 100% simulated synthetic data</strong> — not real-world EV telemetry.
          </p>
        </div>
      </div>

      {error && <div className="alert-error">{error}</div>}

      <form onSubmit={handleCompare} className="filter-grid" style={{ marginBottom: '1rem' }}>
        <label>
          <span>Avg speed (km/h)</span>
          <input
            type="number"
            min="10"
            max="160"
            value={avgSpeedKmh}
            onChange={(e) => setAvgSpeedKmh(e.target.value)}
            required
          />
        </label>

        <label>
          <span>Elevation gain (m)</span>
          <input
            type="number"
            min="0"
            max="5000"
            value={elevationGainM}
            onChange={(e) => setElevationGainM(e.target.value)}
            required
          />
        </label>

        <label>
          <span>Ambient temp (°C)</span>
          <input
            type="number"
            min="-20"
            max="55"
            value={ambientTempC}
            onChange={(e) => setAmbientTempC(e.target.value)}
            required
          />
        </label>

        <label>
          <span>Extra payload (kg)</span>
          <input
            type="number"
            min="0"
            max="1000"
            value={extraPayloadKg}
            onChange={(e) => setExtraPayloadKg(e.target.value)}
            required
          />
        </label>

        <div style={{ display: 'flex', flexDirection: 'column', justifyContent: 'flex-end', gap: '0.5rem' }}>
          <label className="checkbox-row">
            <input type="checkbox" checked={acOn} onChange={(e) => setAcOn(e.target.checked)} />
            <span>A/C On</span>
          </label>
          <button type="submit" className="btn-sm" disabled={loading}>
            {loading ? 'Comparing...' : 'Compare with ML'}
          </button>
        </div>
      </form>

      {comparison && (
        <div className="status-box">
          {!comparison.mlAvailable ? (
            <div className="alert-warn" style={{ marginBottom: '0.75rem' }}>
              {comparison.message}
            </div>
          ) : (
            <div className="alert-warn" style={{ marginBottom: '0.75rem' }}>
              <strong>{comparison.mlPrediction.data_label}:</strong>{' '}
              {comparison.mlPrediction.disclaimer}
            </div>
          )}

          <div className="status-row">
            <span className="label">Rule-based needed energy (incl. 10% reserve)</span>
            <span className="value">{comparison.ruleBased.neededKwh} kWh</span>
          </div>

          {comparison.mlAvailable && (
            <>
              <div className="status-row">
                <span className="label">ML predicted trip energy (before reserve)</span>
                <span className="value">{comparison.mlPrediction.predicted_energy_kwh} kWh</span>
              </div>
              <div className="status-row">
                <span className="label">ML needed energy (incl. 10% reserve)</span>
                <span className="value ok">
                  {comparison.mlPrediction.needed_kwh_with_reserve} kWh
                </span>
              </div>
              <div className="status-row">
                <span className="label">Model version</span>
                <span className="value">{comparison.mlPrediction.model_version}</span>
              </div>
            </>
          )}
        </div>
      )}
    </section>
  );
}
