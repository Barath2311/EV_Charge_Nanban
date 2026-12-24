import { useState } from 'react';
import { apiFetch } from '../api/client.js';

export default function MlComparePanel({
  batteryCapacityKwh,
  currentPercent,
  efficiencyKmPerKwh,
  distanceKm,
}) {
  const [expanded, setExpanded] = useState(false);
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
      <div className="collapsible-header">
        <div>
          <span className="status-pill status-pending">Simulated data</span>
          <h2 style={{ margin: '0.35rem 0 0' }}>Advanced</h2>
        </div>
        <button
          type="button"
          className="btn-secondary btn-sm"
          aria-expanded={expanded}
          onClick={() => setExpanded((prev) => !prev)}
        >
          {expanded ? 'Hide ML estimate ▲' : 'Show ML estimate ▼'}
        </button>
      </div>

      {expanded && (
        <div className="collapsible-body">
          <p className="subtitle" style={{ marginBottom: '1rem' }}>
            Compare against an optional estimate that accounts for speed, elevation, temperature,
            A/C, and payload. <strong>All training data is simulated</strong> — not real-world
            driving data.
          </p>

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

            <div className="ml-submit-col">
              <label className="checkbox-row">
                <input type="checkbox" checked={acOn} onChange={(e) => setAcOn(e.target.checked)} />
                <span>A/C on</span>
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
                  ML estimate is currently unavailable — showing the standard estimate only.
                </div>
              ) : (
                <div className="alert-warn" style={{ marginBottom: '0.75rem' }}>
                  <strong>Simulated data:</strong> {comparison.mlPrediction.disclaimer}
                </div>
              )}

              <div className="status-row">
                <span className="label">Standard needed energy (incl. 10% reserve)</span>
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
        </div>
      )}
    </section>
  );
}
