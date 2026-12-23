import { useState } from 'react';
import { apiFetch } from '../api/client.js';
import RouteMap from '../components/RouteMap.jsx';

const DEFAULT_ORIGIN = { lat: 13.0827, lon: 80.2707 }; // Chennai
const DEFAULT_DEST = { lat: 11.9416, lon: 79.8083 };   // Puducherry

export default function RangeCheckPage() {
  const [origin, setOrigin] = useState(DEFAULT_ORIGIN);
  const [destination, setDestination] = useState(DEFAULT_DEST);
  const [pickMode, setPickMode] = useState('destination');

  const [batteryCapacityKwh, setBatteryCapacityKwh] = useState('40');
  const [currentPercent, setCurrentPercent] = useState('50');
  const [efficiencyKmPerKwh, setEfficiencyKmPerKwh] = useState('6.5');
  const [chargerKw, setChargerKw] = useState('7.4');

  const [result, setResult] = useState(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');

  function handleMapPick(mode, point) {
    if (mode === 'origin') {
      setOrigin(point);
    } else {
      setDestination(point);
    }
  }

  async function handleSubmit(event) {
    event.preventDefault();
    setLoading(true);
    setError('');
    try {
      const data = await apiFetch('/api/range/check', {
        method: 'POST',
        body: JSON.stringify({
          batteryCapacityKwh: Number(batteryCapacityKwh),
          currentPercent: Number(currentPercent),
          efficiencyKmPerKwh: Number(efficiencyKmPerKwh),
          originLat: origin.lat,
          originLon: origin.lon,
          destLat: destination.lat,
          destLon: destination.lon,
          chargerKw: chargerKw ? Number(chargerKw) : null,
        }),
      });
      setResult(data);
    } catch (err) {
      setError(err.message || 'Range check failed.');
    } finally {
      setLoading(false);
    }
  }

  const calc = result?.calculation;
  const route = result?.route;

  return (
    <main className="page-wide">
      <div className="dashboard-header">
        <span className="badge">Range Check • Phase 5</span>
        <h1>Can I Reach My Destination?</h1>
        <p className="subtitle">
          Uses OSRM road routing (with automatic Haversine fallback if OSRM is unreachable) and
          keeps a <strong>10% battery reserve</strong>.
        </p>
      </div>

      {error && <div className="alert-error">{error}</div>}

      <div className="search-layout">
        <section className="card-wide map-panel">
          <div className="filter-tabs" style={{ marginBottom: '0.75rem' }}>
            <button
              type="button"
              className={`tab-btn ${pickMode === 'origin' ? 'tab-active' : ''}`}
              onClick={() => setPickMode('origin')}
            >
              Click Map = Origin (A)
            </button>
            <button
              type="button"
              className={`tab-btn ${pickMode === 'destination' ? 'tab-active' : ''}`}
              onClick={() => setPickMode('destination')}
            >
              Click Map = Destination (B)
            </button>
          </div>

          <RouteMap
            origin={origin}
            destination={destination}
            route={route}
            pickMode={pickMode}
            onPick={handleMapPick}
          />

          <div className="coords-hint">
            A (Origin): <code>{origin.lat.toFixed(4)}, {origin.lon.toFixed(4)}</code> &nbsp;|&nbsp;
            B (Destination): <code>{destination.lat.toFixed(4)}, {destination.lon.toFixed(4)}</code>
          </div>
        </section>

        <section className="card-wide">
          <h2>Vehicle &amp; Trip Inputs</h2>

          <form onSubmit={handleSubmit} className="form">
            <div className="form-row">
              <label>
                <span>Battery capacity (kWh)</span>
                <input
                  type="number"
                  step="0.5"
                  min="1"
                  max="300"
                  value={batteryCapacityKwh}
                  onChange={(e) => setBatteryCapacityKwh(e.target.value)}
                  required
                />
              </label>

              <label>
                <span>Current charge (%)</span>
                <input
                  type="number"
                  step="1"
                  min="0"
                  max="100"
                  value={currentPercent}
                  onChange={(e) => setCurrentPercent(e.target.value)}
                  required
                />
              </label>
            </div>

            <div className="form-row">
              <label>
                <span>Efficiency (km / kWh)</span>
                <input
                  type="number"
                  step="0.1"
                  min="0.5"
                  max="30"
                  value={efficiencyKmPerKwh}
                  onChange={(e) => setEfficiencyKmPerKwh(e.target.value)}
                  required
                />
              </label>

              <label>
                <span>Charger speed (kW)</span>
                <input
                  type="number"
                  step="0.1"
                  min="0.1"
                  max="500"
                  value={chargerKw}
                  onChange={(e) => setChargerKw(e.target.value)}
                />
              </label>
            </div>

            <button type="submit" disabled={loading}>
              {loading ? 'Calculating route & range...' : 'Check Range'}
            </button>
          </form>

          {result && (
            <div className="range-result">
              {route.isFallback && (
                <div className="alert-warn">
                  OSRM was unreachable — showing a <strong>straight-line Haversine estimate</strong>.
                  Actual road distance will be longer.
                </div>
              )}

              <div className={calc.canReachDestination ? 'alert-success' : 'alert-error'}>
                {calc.canReachDestination ? (
                  <strong>You can reach the destination with at least 10% reserve!</strong>
                ) : (
                  <strong>
                    Shortfall: {calc.shortfallKwh} kWh needed before reaching destination.
                  </strong>
                )}
              </div>

              {calc.requiresMultipleStops && (
                <div className="alert-warn">
                  <strong>Multiple charging stops required:</strong> total needed energy (
                  {calc.neededKwh} kWh) exceeds your full battery capacity ({calc.batteryCapacityKwh}{' '}
                  kWh).
                </div>
              )}

              <div className="status-box">
                <div className="status-row">
                  <span className="label">Route distance ({route.source})</span>
                  <span className="value">{route.distanceKm} km</span>
                </div>
                {!route.isFallback && (
                  <div className="status-row">
                    <span className="label">Estimated drive time</span>
                    <span className="value">{route.durationMinutes} min</span>
                  </div>
                )}
                <div className="status-row">
                  <span className="label">Available energy</span>
                  <span className="value">{calc.availableKwh} kWh</span>
                </div>
                <div className="status-row">
                  <span className="label">10% reserve</span>
                  <span className="value">{calc.reserveKwh} kWh</span>
                </div>
                <div className="status-row">
                  <span className="label">Reachable now (after reserve)</span>
                  <span className="value">{calc.reachableKm} km</span>
                </div>
                <div className="status-row">
                  <span className="label">Needed energy (incl. reserve)</span>
                  <span className="value">{calc.neededKwh} kWh</span>
                </div>
                <div className="status-row">
                  <span className="label">Shortfall</span>
                  <span className={`value ${calc.shortfallKwh > 0 ? 'error' : 'ok'}`}>
                    {calc.shortfallKwh} kWh
                  </span>
                </div>
                {calc.estimatedChargingMinutes != null && calc.shortfallKwh > 0 && (
                  <div className="status-row">
                    <span className="label">Est. charging time ({calc.chargerKw} kW)</span>
                    <span className="value">
                      {calc.estimatedChargingMinutes} min ({calc.estimatedChargingHours} hr)
                    </span>
                  </div>
                )}
              </div>

              <p className="coords-hint">{calc.chargingTimeNote}</p>
            </div>
          )}
        </section>
      </div>
    </main>
  );
}
