import { useState } from 'react';
import { apiFetch } from '../api/client.js';
import BookingModal from '../components/BookingModal.jsx';
import MlComparePanel from '../components/MlComparePanel.jsx';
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
  const [plugType, setPlugType] = useState('');
  const [openNowOnly, setOpenNowOnly] = useState(false);

  const [result, setResult] = useState(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');
  const [bookingHost, setBookingHost] = useState(null);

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
      const data = await apiFetch('/api/range/rank-hosts', {
        method: 'POST',
        body: JSON.stringify({
          batteryCapacityKwh: Number(batteryCapacityKwh),
          currentPercent: Number(currentPercent),
          efficiencyKmPerKwh: Number(efficiencyKmPerKwh),
          originLat: origin.lat,
          originLon: origin.lon,
          destLat: destination.lat,
          destLon: destination.lon,
          plugType: plugType || null,
          openNowOnly,
        }),
      });
      setResult(data);
    } catch (err) {
      setError(err.message || 'Range check failed.');
    } finally {
      setLoading(false);
    }
  }

  const calc = result?.directCalculation;
  const route = result?.directRoute;
  const rankedHosts = result?.rankedHosts || [];

  return (
    <main className="page-wide">
      <div className="dashboard-header">
        <span className="badge">Range Check &amp; Host Ranking • Phase 6</span>
        <h1>Check Range &amp; Find Reachable Hosts</h1>
        <p className="subtitle">
          Only hosts within your <strong>reachable range</strong> (keeping a 10% battery reserve)
          are shown. Each host includes its route detour in <code>needed_kWh</code> and a
          transparent normalized score breakdown.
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
            rankedHosts={rankedHosts}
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
                <span>Plug type filter</span>
                <select value={plugType} onChange={(e) => setPlugType(e.target.value)}>
                  <option value="">Any plug</option>
                  <option value="type2">Type 2</option>
                  <option value="ccs2">CCS2</option>
                  <option value="bharat_ac001">Bharat AC-001</option>
                  <option value="bharat_dc001">Bharat DC-001</option>
                  <option value="gb_t">GB/T</option>
                  <option value="wall_15a">15A Wall</option>
                </select>
              </label>
            </div>

            <label className="checkbox-row">
              <input
                type="checkbox"
                checked={openNowOnly}
                onChange={(e) => setOpenNowOnly(e.target.checked)}
              />
              <span>Only show hosts open right now</span>
            </label>

            <button type="submit" disabled={loading}>
              {loading ? 'Routing & ranking reachable hosts...' : 'Check Range & Rank Hosts'}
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
                    Direct shortfall: {calc.shortfallKwh} kWh needed before reaching destination.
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
                  <span className="label">Direct route ({route.source})</span>
                  <span className="value">{route.distanceKm} km</span>
                </div>
                <div className="status-row">
                  <span className="label">Reachable now (after 10% reserve)</span>
                  <span className="value">{result.reachableKm} km</span>
                </div>
                <div className="status-row">
                  <span className="label">Available / Reserve</span>
                  <span className="value">
                    {calc.availableKwh} / {calc.reserveKwh} kWh
                  </span>
                </div>
                <div className="status-row">
                  <span className="label">Needed energy (direct)</span>
                  <span className="value">{calc.neededKwh} kWh</span>
                </div>
              </div>
            </div>
          )}
        </section>
      </div>

      {result && (
        <section className="card-wide" style={{ marginTop: '1.25rem' }}>
          <div className="listing-top">
            <div>
              <h2>Recommended Reachable Hosts ({rankedHosts.length})</h2>
              <p className="subtitle" style={{ marginBottom: '0.75rem' }}>
                {result.message}{' '}
                {result.unreachableCount > 0 && (
                  <span>
                    ({result.unreachableCount} host{result.unreachableCount === 1 ? '' : 's'} hidden
                    as unreachable or filtered out.)
                  </span>
                )}
              </p>
            </div>
          </div>

          {rankedHosts.length === 0 ? (
            <div className="alert-warn">
              <strong>No reachable host found.</strong> You can currently drive up to{' '}
              <strong>{result.reachableKm} km</strong> while keeping your 10% reserve.
            </div>
          ) : (
            <div className="listing-stack">
              {rankedHosts.map((host) => (
                <article key={host.hostId} className="listing-card">
                  <div className="listing-top">
                    <div className="ranked-title">
                      <span className="rank-badge">#{host.rank}</span>
                      <div>
                        <h3>{host.title}</h3>
                        <p className="listing-meta">
                          {host.hostType} • {host.chargerKw} kW • {host.plugType} •{' '}
                          {host.distanceFromOriginKm} km from origin
                        </p>
                      </div>
                    </div>

                    <div className="pill-group">
                      <span className="score-pill">
                        Score {host.scoreBreakdown.totalScore} / 100
                      </span>
                      <span
                        className={`status-pill ${host.isAvailable ? 'status-active' : 'status-paused'}`}
                      >
                        {host.isAvailable ? 'open' : 'closed'}
                      </span>
                    </div>
                  </div>

                  <p className="listing-address">{host.displayAddress}</p>

                  <div className="listing-details">
                    <span>Detour: +{host.detourKm} km ({host.routeSource})</span>
                    <span>₹{Number(host.pricePerKwh).toFixed(2)} / kWh</span>
                    <span>
                      {host.ratingCount > 0
                        ? `★ ${Number(host.avgRating).toFixed(1)} (${host.ratingCount})`
                        : 'New host (neutral prior)'}
                    </span>
                  </div>

                  <div className="listing-details listing-subrow">
                    <span>
                      Needed incl. detour: <strong>{host.neededKwhWithDetour} kWh</strong> •
                      Shortfall: <strong>{host.shortfallKwhWithDetour} kWh</strong>
                    </span>
                    <span>
                      Est. charge: <strong>{host.estimatedChargingMinutes} min</strong> • Est. cost:{' '}
                      <strong>₹{Number(host.estimatedChargingCostInr).toFixed(2)}</strong>
                    </span>
                  </div>

                  <div className="score-grid">
                    <ScoreBar label="Detour (30%)" value={host.scoreBreakdown.detourScore} />
                    <ScoreBar label="Speed (25%)" value={host.scoreBreakdown.speedScore} />
                    <ScoreBar label="Price (20%)" value={host.scoreBreakdown.priceScore} />
                    <ScoreBar label="Rating (15%)" value={host.scoreBreakdown.ratingScore} />
                    <ScoreBar label="Open (10%)" value={host.scoreBreakdown.availabilityScore} />
                  </div>

                  <div className="actions-row" style={{ marginTop: '0.85rem' }}>
                    <button
                      type="button"
                      className="btn-sm"
                      onClick={() => setBookingHost(host)}
                    >
                      Book Slot at #{host.rank}
                    </button>
                  </div>
                </article>
              ))}
            </div>
          )}
        </section>
      )}

      {result && route?.distanceKm > 0 && (
        <MlComparePanel
          batteryCapacityKwh={batteryCapacityKwh}
          currentPercent={currentPercent}
          efficiencyKmPerKwh={efficiencyKmPerKwh}
          distanceKm={route.distanceKm}
        />
      )}

      {bookingHost && (
        <BookingModal
          host={bookingHost}
          defaultKwh={bookingHost.shortfallKwhWithDetour || 10}
          onClose={() => setBookingHost(null)}
        />
      )}
    </main>
  );
}

function ScoreBar({ label, value }) {
  const pct = Math.round(Math.max(0, Math.min(1, value)) * 100);
  return (
    <div className="score-bar-item">
      <div className="score-bar-label">
        <span>{label}</span>
        <strong>{pct}%</strong>
      </div>
      <div className="score-bar-track">
        <div className="score-bar-fill" style={{ width: `${pct}%` }} />
      </div>
    </div>
  );
}
