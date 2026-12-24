import { useEffect, useRef, useState } from 'react';
import { useLocation } from 'react-router-dom';
import { apiFetch } from '../api/client.js';
import BookingModal from '../components/BookingModal.jsx';
import MlComparePanel from '../components/MlComparePanel.jsx';
import RouteMap from '../components/RouteMap.jsx';
import { useAuth } from '../context/AuthContext.jsx';
import { getHostTypeLabel, getPlugTypeLabel, PLUG_TYPE_LABELS } from '../utils/labels.js';
import { COIMBATORE_COORDS, getUserLocation, searchPlace } from '../utils/location.js';
import { clearPendingBooking, readPendingBooking } from '../utils/pendingBooking.js';

const DEFAULT_DEST = { lat: 11.4102, lon: 76.695 }; // Ooty
const EMPTY_HOSTS = [];

export default function RangeCheckPage() {
  const { user, loading: authLoading } = useAuth();
  const location = useLocation();

  const [origin, setOrigin] = useState(COIMBATORE_COORDS);
  const [destination, setDestination] = useState(DEFAULT_DEST);
  const [pickMode, setPickMode] = useState('destination');

  const [originQuery, setOriginQuery] = useState('');
  const [destQuery, setDestQuery] = useState('');
  const [originMatches, setOriginMatches] = useState([]);
  const [destMatches, setDestMatches] = useState([]);
  const [placeBusy, setPlaceBusy] = useState(null); // 'origin' | 'destination' | null
  const [placeError, setPlaceError] = useState('');

  const [batteryCapacityKwh, setBatteryCapacityKwh] = useState('40');
  const [currentPercent, setCurrentPercent] = useState('50');
  const [efficiencyKmPerKwh, setEfficiencyKmPerKwh] = useState('6.5');
  const [plugType, setPlugType] = useState('');
  const [openNowOnly, setOpenNowOnly] = useState(false);

  const [result, setResult] = useState(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');
  const [bookingHost, setBookingHost] = useState(null);
  const [pendingDraft, setPendingDraft] = useState(null);
  const [expandedWhyId, setExpandedWhyId] = useState(null);
  const [selectedHostId, setSelectedHostId] = useState(null);
  const restoredPendingRef = useRef(false);
  const userPickedOriginRef = useRef(false);

  // Default origin to user's location once — only if user hasn't already picked, searched, or clicked.
  useEffect(() => {
    let cancelled = false;
    getUserLocation().then((loc) => {
      if (!cancelled && !userPickedOriginRef.current) {
        setOrigin({ lat: loc.lat, lon: loc.lon });
      }
    });
    return () => {
      cancelled = true;
    };
  }, []);

  // Clear previous range result whenever any trip, vehicle, or filter input changes.
  useEffect(() => {
    setResult(null);
    setExpandedWhyId(null);
    setSelectedHostId(null);
  }, [
    origin.lat,
    origin.lon,
    destination.lat,
    destination.lon,
    batteryCapacityKwh,
    currentPercent,
    efficiencyKmPerKwh,
    plugType,
    openNowOnly,
  ]);

  // Reopen a saved booking draft if redirected through login.
  useEffect(() => {
    if (authLoading || restoredPendingRef.current || user?.role !== 'driver') {
      return;
    }
    const saved = readPendingBooking();
    if (saved && saved.returnPath === location.pathname) {
      restoredPendingRef.current = true;
      setBookingHost(saved.host);
      setPendingDraft(saved);
    }
  }, [authLoading, user, location.pathname]);

  function handleMapPick(mode, point) {
    if (mode === 'origin') {
      userPickedOriginRef.current = true;
      setOrigin(point);
      setOriginMatches([]);
    } else {
      setDestination(point);
      setDestMatches([]);
    }
  }

  async function handlePlaceSearch(target) {
    if (target === 'origin') {
      userPickedOriginRef.current = true;
    }
    const query = target === 'origin' ? originQuery : destQuery;
    setPlaceError('');
    setPlaceBusy(target);

    try {
      const matches = await searchPlace(query);
      if (target === 'origin') {
        setOriginMatches(matches);
      } else {
        setDestMatches(matches);
      }
    } catch (err) {
      setPlaceError(err.message || 'Place search failed.');
    } finally {
      setPlaceBusy(null);
    }
  }

  function handleSelectPlace(target, place) {
    if (target === 'origin') {
      userPickedOriginRef.current = true;
      setOrigin({ lat: place.lat, lon: place.lon });
      setOriginQuery(place.label.split(',')[0]);
      setOriginMatches([]);
    } else {
      setDestination({ lat: place.lat, lon: place.lon });
      setDestQuery(place.label.split(',')[0]);
      setDestMatches([]);
    }
  }

  async function handleUseMyLocationForOrigin() {
    userPickedOriginRef.current = true;
    setPlaceError('');
    const loc = await getUserLocation();
    setOrigin({ lat: loc.lat, lon: loc.lon });
    setOriginMatches([]);
    if (loc.fromGeolocation) {
      setOriginQuery('My location');
    } else {
      setPlaceError('Could not read your location. Search by place name or click the map.');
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

  function handleCloseModal() {
    clearPendingBooking();
    setBookingHost(null);
    setPendingDraft(null);
  }

  const calc = result?.directCalculation;
  const route = result?.directRoute;
  const rankedHosts = result?.rankedHosts ?? EMPTY_HOSTS;

  return (
    <main className="page-wide">
      <div className="dashboard-header">
        <span className="badge">Trip Planner</span>
        <h1>Check Range &amp; Find Reachable Hosts</h1>
        <p className="subtitle">
          See whether you can reach your destination with a <strong>10% battery reserve</strong>,
          and compare only the verified chargers you can actually reach along the way.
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
            selectedHostId={selectedHostId}
            onSelectHost={setSelectedHostId}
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

          <div className="place-search-group">
            <label className="field-label" htmlFor="origin-search">
              Origin place
            </label>
            <div className="place-search-row">
              <input
                id="origin-search"
                type="text"
                placeholder="e.g., Coimbatore"
                value={originQuery}
                onChange={(e) => setOriginQuery(e.target.value)}
                onKeyDown={(e) => {
                  if (e.key === 'Enter') {
                    e.preventDefault();
                    handlePlaceSearch('origin');
                  }
                }}
              />
              <button
                type="button"
                className="btn-secondary btn-sm"
                disabled={placeBusy === 'origin'}
                onClick={() => handlePlaceSearch('origin')}
              >
                {placeBusy === 'origin' ? '...' : 'Search'}
              </button>
              <button
                type="button"
                className="btn-secondary btn-sm"
                onClick={handleUseMyLocationForOrigin}
              >
                Use my location
              </button>
            </div>
            {originMatches.length > 0 && (
              <ul className="place-results">
                {originMatches.map((m, idx) => (
                  <li key={idx}>
                    <button
                      type="button"
                      className="place-option"
                      onClick={() => handleSelectPlace('origin', m)}
                    >
                      {m.label}
                    </button>
                  </li>
                ))}
              </ul>
            )}

            <label className="field-label" htmlFor="dest-search" style={{ marginTop: '0.75rem' }}>
              Destination place
            </label>
            <div className="place-search-row">
              <input
                id="dest-search"
                type="text"
                placeholder="e.g., Ooty, Madurai, Chennai"
                value={destQuery}
                onChange={(e) => setDestQuery(e.target.value)}
                onKeyDown={(e) => {
                  if (e.key === 'Enter') {
                    e.preventDefault();
                    handlePlaceSearch('destination');
                  }
                }}
              />
              <button
                type="button"
                className="btn-secondary btn-sm"
                disabled={placeBusy === 'destination'}
                onClick={() => handlePlaceSearch('destination')}
              >
                {placeBusy === 'destination' ? '...' : 'Search'}
              </button>
            </div>
            {destMatches.length > 0 && (
              <ul className="place-results">
                {destMatches.map((m, idx) => (
                  <li key={idx}>
                    <button
                      type="button"
                      className="place-option"
                      onClick={() => handleSelectPlace('destination', m)}
                    >
                      {m.label}
                    </button>
                  </li>
                ))}
              </ul>
            )}

            {placeError && <p className="error" style={{ fontSize: '0.84rem', margin: '0.45rem 0 0' }}>{placeError}</p>}
          </div>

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
                  {Object.entries(PLUG_TYPE_LABELS).map(([value, label]) => (
                    <option key={value} value={value}>
                      {label}
                    </option>
                  ))}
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
              {loading ? 'Checking route & chargers...' : 'Check Range & Rank Hosts'}
            </button>
          </form>

          {result && (
            <div className="range-result">
              {route.isFallback && (
                <div className="alert-warn">
                  Road routing is temporarily unavailable — showing a{' '}
                  <strong>straight-line distance estimate</strong>. Actual driving distance will be
                  longer.
                </div>
              )}

              <div
                className={`reach-card ${
                  calc.canReachDestination
                    ? 'reach-yes'
                    : calc.requiresMultipleStops
                      ? 'reach-multi'
                      : 'reach-no'
                }`}
              >
                <span className="reach-kicker">Can you reach your destination?</span>
                <strong className="reach-verdict">
                  {calc.canReachDestination
                    ? 'Yes — enough charge'
                    : calc.requiresMultipleStops
                      ? 'Multiple stops needed'
                      : 'Charging stop needed'}
                </strong>
                <p className="reach-detail">
                  {calc.canReachDestination
                    ? `You can travel ${result.reachableKm} km while keeping your 10% reserve (${calc.reserveKwh} kWh).`
                    : `Shortfall of ${calc.shortfallKwh} kWh on this ${route.distanceKm} km trip (keeping a 10% reserve).`}
                </p>
              </div>

              <div className="status-box">
                <div className="status-row">
                  <span className="label">
                    Direct distance{route.isFallback ? ' (straight-line est.)' : ''}
                  </span>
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
                <article
                  key={host.hostId}
                  className={`listing-card clickable-card ${selectedHostId === host.hostId ? 'card-selected' : ''}`}
                  onClick={() => setSelectedHostId(host.hostId)}
                >
                  <div className="listing-top">
                    <div className="ranked-title">
                      <span className="rank-badge">#{host.rank}</span>
                      <div>
                        <h3>{host.title}</h3>
                        <p className="listing-meta">
                          {getHostTypeLabel(host.hostType)} • {host.chargerKw} kW • {getPlugTypeLabel(host.plugType)} •{' '}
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
                    <span>
                      Detour: +{host.detourKm} km{host.isRouteFallback ? ' (est.)' : ''}
                    </span>
                    <span>₹{Number(host.pricePerKwh).toFixed(2)} / kWh</span>
                    <span>
                      {host.ratingCount > 0
                        ? `★ ${Number(host.avgRating).toFixed(1)} (${host.ratingCount})`
                        : 'New host'}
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

                  {expandedWhyId === host.hostId && (
                    <div className="score-grid">
                      <ScoreBar label="Detour (30%)" value={host.scoreBreakdown.detourScore} />
                      <ScoreBar label="Speed (25%)" value={host.scoreBreakdown.speedScore} />
                      <ScoreBar label="Price (20%)" value={host.scoreBreakdown.priceScore} />
                      <ScoreBar label="Rating (15%)" value={host.scoreBreakdown.ratingScore} />
                      <ScoreBar label="Open (10%)" value={host.scoreBreakdown.availabilityScore} />
                    </div>
                  )}

                  <div className="actions-row" style={{ marginTop: '0.85rem' }}>
                    <button
                      type="button"
                      className="btn-sm"
                      onClick={() => {
                        setPendingDraft(null);
                        setBookingHost(host);
                      }}
                    >
                      Book Slot at #{host.rank}
                    </button>
                    <button
                      type="button"
                      className="btn-secondary btn-sm"
                      aria-expanded={expandedWhyId === host.hostId}
                      onClick={() =>
                        setExpandedWhyId((prev) => (prev === host.hostId ? null : host.hostId))
                      }
                    >
                      {expandedWhyId === host.hostId ? 'Hide details ▲' : 'Why this host? ▼'}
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
          initialDraft={pendingDraft}
          onClose={handleCloseModal}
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
