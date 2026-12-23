import { useEffect, useState } from 'react';
import { apiFetch } from '../api/client.js';
import BookingModal from '../components/BookingModal.jsx';
import SearchMap from '../components/SearchMap.jsx';

const DEFAULT_CENTER = { lat: 13.0827, lon: 80.2707 }; // Chennai

export default function MapSearchPage() {
  const [center, setCenter] = useState(DEFAULT_CENTER);
  const [radiusKm, setRadiusKm] = useState('25');
  const [hostType, setHostType] = useState('');
  const [plugType, setPlugType] = useState('');
  const [minKw, setMinKw] = useState('');
  const [maxPrice, setMaxPrice] = useState('');
  const [openNow, setOpenNow] = useState(false);

  const [hosts, setHosts] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [geoMessage, setGeoMessage] = useState('');
  const [selectedHostId, setSelectedHostId] = useState(null);
  const [bookingHost, setBookingHost] = useState(null);

  async function runSearch(nextCenter = center) {
    setLoading(true);
    setError('');

    const params = new URLSearchParams({
      lat: String(nextCenter.lat),
      lon: String(nextCenter.lon),
      radiusKm: String(Number(radiusKm) || 25),
    });

    if (hostType) params.set('hostType', hostType);
    if (plugType) params.set('plugType', plugType);
    if (minKw !== '') params.set('minKw', minKw);
    if (maxPrice !== '') params.set('maxPrice', maxPrice);
    if (openNow) params.set('openNow', 'true');

    try {
      const data = await apiFetch(`/api/search/hosts?${params.toString()}`);
      setHosts(data);
    } catch (err) {
      setError(err.message || 'Search failed.');
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    runSearch(center);
  }, [center.lat, center.lon, hostType, plugType, openNow]);

  function handleUseMyLocation() {
    setGeoMessage('');
    if (!navigator.geolocation) {
      setGeoMessage('Geolocation is not supported in this browser.');
      return;
    }

    navigator.geolocation.getCurrentPosition(
      (position) => {
        setCenter({
          lat: Number(position.coords.latitude.toFixed(6)),
          lon: Number(position.coords.longitude.toFixed(6)),
        });
      },
      () => {
        setGeoMessage('Location permission denied. Click directly on the map to choose a center.');
      }
    );
  }

  function handleFilterSubmit(event) {
    event.preventDefault();
    runSearch(center);
  }

  return (
    <main className="page-wide">
      <div className="dashboard-header">
        <span className="badge">Map Search • Phase 4</span>
        <h1>Find Verified Chargers Near You</h1>
        <p className="subtitle">
          Showing only <strong>verified &amp; active</strong> hosts powered by PostGIS spatial
          search. Click anywhere on the map to move your search center. Home-host pins are shown
          with an approximate privacy circle until booking is confirmed.
        </p>
      </div>

      <form onSubmit={handleFilterSubmit} className="filter-bar card-wide">
        <div className="filter-grid">
          <label>
            <span>Radius (km)</span>
            <input
              type="number"
              min="1"
              max="500"
              value={radiusKm}
              onChange={(e) => setRadiusKm(e.target.value)}
            />
          </label>

          <label>
            <span>Host type</span>
            <select value={hostType} onChange={(e) => setHostType(e.target.value)}>
              <option value="">All types</option>
              <option value="hotel">Hotel</option>
              <option value="restaurant">Restaurant</option>
              <option value="market">Market</option>
              <option value="home">Home</option>
            </select>
          </label>

          <label>
            <span>Plug type</span>
            <select value={plugType} onChange={(e) => setPlugType(e.target.value)}>
              <option value="">All plugs</option>
              <option value="type2">Type 2</option>
              <option value="ccs2">CCS2</option>
              <option value="bharat_ac001">Bharat AC-001</option>
              <option value="bharat_dc001">Bharat DC-001</option>
              <option value="gb_t">GB/T</option>
              <option value="wall_15a">15A Wall</option>
            </select>
          </label>

          <label>
            <span>Min kW</span>
            <input
              type="number"
              step="0.5"
              min="0"
              placeholder="Any"
              value={minKw}
              onChange={(e) => setMinKw(e.target.value)}
            />
          </label>

          <label>
            <span>Max ₹/kWh</span>
            <input
              type="number"
              step="1"
              min="0"
              placeholder="Any"
              value={maxPrice}
              onChange={(e) => setMaxPrice(e.target.value)}
            />
          </label>
        </div>

        <div className="filter-actions">
          <label className="checkbox-row">
            <input
              type="checkbox"
              checked={openNow}
              onChange={(e) => setOpenNow(e.target.checked)}
            />
            <span>Open now only</span>
          </label>

          <div className="actions-row" style={{ marginTop: 0 }}>
            <button type="button" className="btn-secondary btn-sm" onClick={handleUseMyLocation}>
              Use My Location
            </button>
            <button type="submit" className="btn-sm" disabled={loading}>
              {loading ? 'Searching...' : 'Apply Filters'}
            </button>
          </div>
        </div>

        {geoMessage && <p className="coords-hint">{geoMessage}</p>}
      </form>

      {error && <div className="alert-error">{error}</div>}

      <div className="search-layout">
        <section className="card-wide map-panel">
          <SearchMap
            center={center}
            radiusKm={Number(radiusKm) || 25}
            hosts={hosts}
            onCenterChange={setCenter}
            selectedHostId={selectedHostId}
          />
          <div className="map-legend">
            <span><i className="dot" style={{ background: '#0369a1' }} /> Hotel</span>
            <span><i className="dot" style={{ background: '#c2410c' }} /> Restaurant</span>
            <span><i className="dot" style={{ background: '#7e22ce' }} /> Market</span>
            <span><i className="dot dot-dashed" style={{ background: '#0b6e4f' }} /> Home (approx. area)</span>
          </div>
        </section>

        <section className="card-wide results-panel">
          <h2>Results ({hosts.length})</h2>
          {loading && <p className="label">Searching chargers...</p>}

          {!loading && hosts.length === 0 && (
            <p className="subtitle">
              No verified hosts found within {Number(radiusKm) || 25} km matching your filters. Try
              widening the radius or clearing filters.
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
                      {host.hostType} • {host.chargerKw} kW • {host.plugType}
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
        <BookingModal host={bookingHost} onClose={() => setBookingHost(null)} />
      )}
    </main>
  );
}
