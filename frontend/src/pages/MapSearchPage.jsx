import { useEffect, useRef, useState } from 'react';
import { useLocation } from 'react-router-dom';
import { apiFetch } from '../api/client.js';
import BookingModal from '../components/BookingModal.jsx';
import LoadingSkeleton from '../components/LoadingSkeleton.jsx';
import SearchMap from '../components/SearchMap.jsx';
import { useAuth } from '../context/AuthContext.jsx';
import {
  getHostTypeLabel,
  getPlugTypeLabel,
  HOST_TYPE_LABELS,
  PLUG_TYPE_LABELS,
} from '../utils/labels.js';
import { COIMBATORE_COORDS, getUserLocation } from '../utils/location.js';
import { clearPendingBooking, readPendingBooking } from '../utils/pendingBooking.js';

const EMPTY_FILTERS = {
  radiusKm: '25',
  hostType: '',
  plugType: '',
  minKw: '',
  maxPrice: '',
  openNow: false,
};

export default function MapSearchPage() {
  const { user, loading: authLoading } = useAuth();
  const location = useLocation();

  const [center, setCenter] = useState(COIMBATORE_COORDS);
  const [centerReady, setCenterReady] = useState(false);

  // Draft form filters vs last-applied filters so ALL filters behave identically.
  const [filters, setFilters] = useState(EMPTY_FILTERS);
  const [appliedFilters, setAppliedFilters] = useState(EMPTY_FILTERS);

  const [hosts, setHosts] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [geoMessage, setGeoMessage] = useState('');
  const [selectedHostId, setSelectedHostId] = useState(null);
  const [bookingHost, setBookingHost] = useState(null);
  const [pendingDraft, setPendingDraft] = useState(null);
  const [filtersOpen, setFiltersOpen] = useState(() =>
    typeof window === 'undefined' ? true : window.innerWidth > 600
  );
  const restoredPendingRef = useRef(false);
  const userMovedCenterRef = useRef(false);

  const activeFilterCount = [
    appliedFilters.hostType,
    appliedFilters.plugType,
    appliedFilters.minKw,
    appliedFilters.maxPrice,
    appliedFilters.openNow ? 'open' : '',
    appliedFilters.radiusKm !== '25' ? 'radius' : '',
  ].filter(Boolean).length;

  async function runSearch(nextCenter, activeFilters) {
    setLoading(true);
    setError('');

    const params = new URLSearchParams({
      lat: String(nextCenter.lat),
      lon: String(nextCenter.lon),
      radiusKm: String(Number(activeFilters.radiusKm) || 25),
    });

    if (activeFilters.hostType) params.set('hostType', activeFilters.hostType);
    if (activeFilters.plugType) params.set('plugType', activeFilters.plugType);
    if (activeFilters.minKw !== '') params.set('minKw', activeFilters.minKw);
    if (activeFilters.maxPrice !== '') params.set('maxPrice', activeFilters.maxPrice);
    if (activeFilters.openNow) params.set('openNow', 'true');

    try {
      const data = await apiFetch(`/api/search/hosts?${params.toString()}`);
      setHosts(data);
    } catch (err) {
      setError(err.message || 'Search failed.');
    } finally {
      setLoading(false);
    }
  }

  // Default map to user's location once — only if the user hasn't already picked or clicked a center.
  useEffect(() => {
    let cancelled = false;
    getUserLocation().then((loc) => {
      if (cancelled || userMovedCenterRef.current) return;
      setCenter({ lat: loc.lat, lon: loc.lon });
      setCenterReady(true);
      if (!loc.fromGeolocation) {
        setGeoMessage('Showing Coimbatore by default. Click the map or use "Use my location".');
      }
    });
    return () => {
      cancelled = true;
    };
  }, []);

  function handleUserCenterChange(nextCenter) {
    userMovedCenterRef.current = true;
    setCenter(nextCenter);
    setCenterReady(true);
    setGeoMessage('');
  }

  // Re-run whenever the map center or applied filters change.
  useEffect(() => {
    if (!centerReady) return;
    runSearch(center, appliedFilters);
  }, [center.lat, center.lon, centerReady, appliedFilters]);

  // Reopen a saved booking draft if the user was redirected through login.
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

  function updateFilter(name, value) {
    setFilters((prev) => ({ ...prev, [name]: value }));
  }

  function handleFilterSubmit(event) {
    event.preventDefault();
    setAppliedFilters({ ...filters });
  }

  function handleResetFilters() {
    setFilters(EMPTY_FILTERS);
    setAppliedFilters(EMPTY_FILTERS);
  }

  async function handleUseMyLocation() {
    userMovedCenterRef.current = true;
    setGeoMessage('');
    const loc = await getUserLocation();
    setCenter({ lat: loc.lat, lon: loc.lon });
    setCenterReady(true);
    if (!loc.fromGeolocation) {
      setGeoMessage('Location unavailable. Click directly on the map to choose a center.');
    }
  }

  function handleCloseModal() {
    clearPendingBooking();
    setBookingHost(null);
    setPendingDraft(null);
  }

  return (
    <main className="page-wide">
      <div className="dashboard-header">
        <span className="badge">Charger Map</span>
        <h1>Find Verified Chargers Near You</h1>
        <p className="subtitle">
          Showing verified, active hosts near your chosen area. Click anywhere on the map to move
          the search center. Home chargers show an approximate area until your booking is confirmed.
        </p>
      </div>

      <form onSubmit={handleFilterSubmit} className="filter-bar card-wide">
        <div className="filter-header">
          <button
            type="button"
            className="btn-secondary btn-sm filter-toggle"
            aria-expanded={filtersOpen}
            aria-controls="map-filters-body"
            onClick={() => setFiltersOpen((prev) => !prev)}
          >
            <span>
              Filters{activeFilterCount > 0 ? ` (${activeFilterCount})` : ''}
            </span>
            <span aria-hidden="true">{filtersOpen ? '▲' : '▼'}</span>
          </button>

          <button type="button" className="btn-secondary btn-sm" onClick={handleUseMyLocation}>
            Use my location
          </button>
        </div>

        {filtersOpen && (
          <div id="map-filters-body" className="filter-body">
            <div className="filter-grid">
              <label>
                <span>Radius (km)</span>
                <input
                  type="number"
                  min="1"
                  max="500"
                  value={filters.radiusKm}
                  onChange={(e) => updateFilter('radiusKm', e.target.value)}
                />
              </label>

              <label>
                <span>Host type</span>
                <select
                  value={filters.hostType}
                  onChange={(e) => updateFilter('hostType', e.target.value)}
                >
                  <option value="">All types</option>
                  {Object.entries(HOST_TYPE_LABELS).map(([value, label]) => (
                    <option key={value} value={value}>
                      {label}
                    </option>
                  ))}
                </select>
              </label>

              <label>
                <span>Plug type</span>
                <select
                  value={filters.plugType}
                  onChange={(e) => updateFilter('plugType', e.target.value)}
                >
                  <option value="">All plugs</option>
                  {Object.entries(PLUG_TYPE_LABELS).map(([value, label]) => (
                    <option key={value} value={value}>
                      {label}
                    </option>
                  ))}
                </select>
              </label>

              <label>
                <span>Min kW</span>
                <input
                  type="number"
                  step="0.5"
                  min="0"
                  placeholder="Any"
                  value={filters.minKw}
                  onChange={(e) => updateFilter('minKw', e.target.value)}
                />
              </label>

              <label>
                <span>Max ₹/kWh</span>
                <input
                  type="number"
                  step="1"
                  min="0"
                  placeholder="Any"
                  value={filters.maxPrice}
                  onChange={(e) => updateFilter('maxPrice', e.target.value)}
                />
              </label>
            </div>

            <div className="filter-actions">
              <label className="checkbox-row">
                <input
                  type="checkbox"
                  checked={filters.openNow}
                  onChange={(e) => updateFilter('openNow', e.target.checked)}
                />
                <span>Open now only</span>
              </label>

              <div className="actions-row" style={{ marginTop: 0 }}>
                <button type="button" className="btn-secondary btn-sm" onClick={handleResetFilters}>
                  Reset
                </button>
                <button type="submit" className="btn-sm" disabled={loading}>
                  {loading ? 'Searching...' : 'Apply Filters'}
                </button>
              </div>
            </div>
          </div>
        )}

        {geoMessage && <p className="coords-hint">{geoMessage}</p>}
      </form>

      {error && <div className="alert-error">{error}</div>}

      <div className="search-layout">
        <section className="card-wide map-panel">
          <SearchMap
            center={center}
            radiusKm={Number(appliedFilters.radiusKm) || 25}
            hosts={hosts}
            onCenterChange={handleUserCenterChange}
            selectedHostId={selectedHostId}
            onSelectHost={setSelectedHostId}
          />
          <div className="map-legend">
            <span><i className="dot dot-hotel" /> Hotel</span>
            <span><i className="dot dot-restaurant" /> Restaurant</span>
            <span><i className="dot dot-market" /> Market</span>
            <span><i className="dot dot-home dot-dashed" /> Home (approx. area)</span>
          </div>
        </section>

        <section className="card-wide results-panel">
          <h2>Results ({hosts.length})</h2>
          {loading && <LoadingSkeleton count={3} />}

          {!loading && hosts.length === 0 && (
            <p className="subtitle">
              No verified hosts found within {Number(appliedFilters.radiusKm) || 25} km matching
              your filters. Try widening the radius or clicking Reset.
            </p>
          )}

          <div className="listing-stack">
            {hosts.map((host) => (
              <article
                key={host.id}
                className={`listing-card clickable-card ${selectedHostId === host.id ? 'card-selected' : ''}`}
                onClick={() => setSelectedHostId(host.id)}
              >
                <div className="listing-top">
                  <div>
                    <h3>{host.title}</h3>
                    <p className="listing-meta">
                      {getHostTypeLabel(host.hostType)} • {host.chargerKw} kW • {getPlugTypeLabel(host.plugType)}
                    </p>
                  </div>
                  <span className={`status-pill ${host.isOpenNow ? 'status-active' : 'status-paused'}`}>
                    {host.isOpenNow ? 'open' : 'closed'}
                  </span>
                </div>

                <p className="listing-address">{host.displayAddress}</p>

                <div className="listing-details">
                  <span>₹{Number(host.pricePerKwh).toFixed(2)} / kWh</span>
                  <span>{host.distanceKm != null ? `${host.distanceKm} km` : host.city}</span>
                </div>

                <div className="listing-details listing-subrow">
                  <span>
                    {host.is24Hours ? 'Open 24 hours' : `${host.openTime} – ${host.closeTime}`}
                  </span>
                  <span>
                    {host.ratingCount > 0
                      ? `★ ${Number(host.avgRating).toFixed(1)} (${host.ratingCount})`
                      : 'New host'}
                  </span>
                </div>

                <div className="actions-row" style={{ marginTop: '0.75rem' }}>
                  <button
                    type="button"
                    className="btn-sm"
                    onClick={(e) => {
                      e.stopPropagation();
                      setPendingDraft(null);
                      setBookingHost(host);
                    }}
                  >
                    Book Slot
                  </button>
                </div>
              </article>
            ))}
          </div>
        </section>
      </div>

      {bookingHost && (
        <BookingModal
          host={bookingHost}
          initialDraft={pendingDraft}
          onClose={handleCloseModal}
        />
      )}
    </main>
  );
}
