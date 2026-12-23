import { useEffect, useState } from 'react';
import { apiFetch } from '../api/client.js';
import LocationPickerMap from '../components/LocationPickerMap.jsx';

const HOST_TYPES = [
  { value: 'hotel', label: 'Hotel / Stay' },
  { value: 'restaurant', label: 'Restaurant / Cafe' },
  { value: 'market', label: 'Shopping Market / Mall' },
  { value: 'home', label: 'Home Owner' },
];

const PLUG_TYPES = [
  { value: 'type2', label: 'Type 2 (AC)' },
  { value: 'ccs2', label: 'CCS2 (DC Fast)' },
  { value: 'bharat_ac001', label: 'Bharat AC-001' },
  { value: 'bharat_dc001', label: 'Bharat DC-001' },
  { value: 'gb_t', label: 'GB/T' },
  { value: 'wall_15a', label: '15A Wall Socket' },
];

const INITIAL_FORM = {
  title: '',
  hostType: 'home',
  description: '',
  addressLine: '',
  city: 'Chennai',
  latitude: 13.0827,
  longitude: 80.2707,
  chargerKw: '7.4',
  plugType: 'type2',
  pricePerKwh: '15',
  is24Hours: false,
  openTime: '08:00',
  closeTime: '22:00',
  timezone: 'Asia/Kolkata',
};

export default function HostDashboardPage() {
  const [listings, setListings] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [editingId, setEditingId] = useState(null);
  const [form, setForm] = useState(INITIAL_FORM);
  const [submitting, setSubmitting] = useState(false);

  async function loadListings() {
    setLoading(true);
    setError('');
    try {
      const data = await apiFetch('/api/host/listings');
      setListings(data);
    } catch (err) {
      setError(err.message || 'Could not load your listings.');
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    loadListings();
  }, []);

  function updateField(name, value) {
    setForm((prev) => ({ ...prev, [name]: value }));
  }

  function handleEdit(listing) {
    setEditingId(listing.id);
    setNotice('');
    setError('');
    setForm({
      title: listing.title,
      hostType: listing.hostType,
      description: listing.description || '',
      addressLine: listing.addressLine,
      city: listing.city,
      latitude: listing.latitude,
      longitude: listing.longitude,
      chargerKw: String(listing.chargerKw),
      plugType: listing.plugType,
      pricePerKwh: String(listing.pricePerKwh),
      is24Hours: listing.is24Hours,
      openTime: listing.openTime || '08:00',
      closeTime: listing.closeTime || '22:00',
      timezone: listing.timezone || 'Asia/Kolkata',
    });
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  function handleReset() {
    setEditingId(null);
    setForm(INITIAL_FORM);
  }

  async function handleSubmit(event) {
    event.preventDefault();
    setError('');
    setNotice('');
    setSubmitting(true);

    const payload = {
      title: form.title,
      hostType: form.hostType,
      description: form.description || null,
      addressLine: form.addressLine,
      city: form.city,
      latitude: Number(form.latitude),
      longitude: Number(form.longitude),
      chargerKw: Number(form.chargerKw),
      plugType: form.plugType,
      pricePerKwh: Number(form.pricePerKwh),
      is24Hours: form.is24Hours,
      openTime: form.is24Hours ? null : form.openTime,
      closeTime: form.is24Hours ? null : form.closeTime,
      timezone: form.timezone,
    };

    try {
      if (editingId) {
        await apiFetch(`/api/host/listings/${editingId}`, {
          method: 'PUT',
          body: JSON.stringify(payload),
        });
        setNotice(
          'Listing updated. Changes to location, charger speed, plug type, host type, or address require re-verification by an Admin.'
        );
      } else {
        await apiFetch('/api/host/listings', {
          method: 'POST',
          body: JSON.stringify(payload),
        });
        setNotice('Listing submitted! Status is Pending until an Admin verifies it.');
      }

      handleReset();
      await loadListings();
    } catch (err) {
      setError(err.message || 'Could not save listing.');
    } finally {
      setSubmitting(false);
    }
  }

  async function handleToggleActive(listing) {
    setError('');
    setNotice('');
    try {
      await apiFetch(`/api/host/listings/${listing.id}/status`, {
        method: 'PATCH',
        body: JSON.stringify({ isActive: !listing.isActive }),
      });
      setNotice(`Listing ${listing.isActive ? 'paused' : 'reactivated'}.`);
      await loadListings();
    } catch (err) {
      setError(err.message || 'Could not update listing status.');
    }
  }

  return (
    <main className="page-wide">
      <div className="dashboard-header">
        <div>
          <span className="badge">Host Dashboard • Phase 2</span>
          <h1>Manage Your Chargers</h1>
          <p className="subtitle">
            All new listings start as <strong>pending</strong> until verified by an Admin. For{' '}
            <strong>home</strong> hosts, only an approximate pin will be shown publicly until a
            booking is confirmed.
          </p>
        </div>
      </div>

      {error && <div className="alert-error">{error}</div>}
      {notice && <div className="alert-success">{notice}</div>}

      <div className="dashboard-grid">
        <section className="card-wide">
          <h2>{editingId ? 'Edit Charger Listing' : 'Add a New Charger'}</h2>

          <form onSubmit={handleSubmit} className="form">
            <label>
              <span>Listing title</span>
              <input
                type="text"
                value={form.title}
                onChange={(e) => updateField('title', e.target.value)}
                placeholder="e.g., Green Stay Hotel Fast AC Charger"
                minLength={3}
                maxLength={120}
                required
              />
            </label>

            <div className="form-row">
              <label>
                <span>Host type</span>
                <select
                  value={form.hostType}
                  onChange={(e) => updateField('hostType', e.target.value)}
                >
                  {HOST_TYPES.map((type) => (
                    <option key={type.value} value={type.value}>
                      {type.label}
                    </option>
                  ))}
                </select>
              </label>

              <label>
                <span>Plug type</span>
                <select
                  value={form.plugType}
                  onChange={(e) => updateField('plugType', e.target.value)}
                >
                  {PLUG_TYPES.map((plug) => (
                    <option key={plug.value} value={plug.value}>
                      {plug.label}
                    </option>
                  ))}
                </select>
              </label>
            </div>

            <div className="form-row">
              <label>
                <span>Charger speed (kW)</span>
                <input
                  type="number"
                  step="0.1"
                  min="0.1"
                  max="500"
                  value={form.chargerKw}
                  onChange={(e) => updateField('chargerKw', e.target.value)}
                  required
                />
              </label>

              <label>
                <span>Price per kWh (₹ INR)</span>
                <input
                  type="number"
                  step="0.5"
                  min="0"
                  max="500"
                  value={form.pricePerKwh}
                  onChange={(e) => updateField('pricePerKwh', e.target.value)}
                  required
                />
              </label>
            </div>

            <label>
              <span>Exact address</span>
              <input
                type="text"
                value={form.addressLine}
                onChange={(e) => updateField('addressLine', e.target.value)}
                placeholder="Street, landmark, gate/parking bay details"
                minLength={5}
                maxLength={300}
                required
              />
            </label>

            <label>
              <span>City</span>
              <input
                type="text"
                value={form.city}
                onChange={(e) => updateField('city', e.target.value)}
                minLength={2}
                maxLength={100}
                required
              />
            </label>

            <div>
              <span className="field-label">Pick exact charger location (click or drag pin)</span>
              <LocationPickerMap
                latitude={Number(form.latitude)}
                longitude={Number(form.longitude)}
                onChange={(lat, lng) => {
                  setForm((prev) => ({ ...prev, latitude: lat, longitude: lng }));
                }}
              />
              <div className="coords-hint">
                Latitude: <code>{Number(form.latitude).toFixed(6)}</code> &nbsp;|&nbsp; Longitude:{' '}
                <code>{Number(form.longitude).toFixed(6)}</code>
              </div>
            </div>

            <label className="checkbox-row">
              <input
                type="checkbox"
                checked={form.is24Hours}
                onChange={(e) => updateField('is24Hours', e.target.checked)}
              />
              <span>Open 24 hours</span>
            </label>

            {!form.is24Hours && (
              <div className="form-row">
                <label>
                  <span>Open time ({form.timezone})</span>
                  <input
                    type="time"
                    value={form.openTime}
                    onChange={(e) => updateField('openTime', e.target.value)}
                    required
                  />
                </label>

                <label>
                  <span>Close time ({form.timezone})</span>
                  <input
                    type="time"
                    value={form.closeTime}
                    onChange={(e) => updateField('closeTime', e.target.value)}
                    required
                  />
                </label>
              </div>
            )}

            <label>
              <span>Notes / description (optional)</span>
              <textarea
                rows={3}
                value={form.description}
                onChange={(e) => updateField('description', e.target.value)}
                placeholder="Parking instructions, restroom/cafe availability, gate info..."
                maxLength={1000}
              />
            </label>

            <div className="actions-row">
              <button type="submit" disabled={submitting}>
                {submitting
                  ? 'Saving...'
                  : editingId
                    ? 'Save Changes'
                    : 'Submit Listing'}
              </button>
              {editingId && (
                <button type="button" className="btn-secondary" onClick={handleReset}>
                  Cancel Edit
                </button>
              )}
            </div>
          </form>
        </section>

        <section className="card-wide">
          <h2>My Listings ({listings.length})</h2>

          {loading && <p className="label">Loading listings...</p>}

          {!loading && listings.length === 0 && (
            <p className="subtitle">No chargers listed yet. Add your first charger using the form.</p>
          )}

          <div className="listing-stack">
            {listings.map((item) => (
              <article key={item.id} className="listing-card">
                <div className="listing-top">
                  <div>
                    <h3>{item.title}</h3>
                    <p className="listing-meta">
                      {item.hostType} • {item.city} • {item.chargerKw} kW • {item.plugType}
                    </p>
                  </div>
                  <div className="pill-group">
                    <span className={`status-pill status-${item.verificationStatus}`}>
                      {item.verificationStatus}
                    </span>
                    <span className={`status-pill ${item.isActive ? 'status-active' : 'status-paused'}`}>
                      {item.isActive ? 'active' : 'paused'}
                    </span>
                  </div>
                </div>

                <p className="listing-address">{item.addressLine}</p>

                <div className="listing-details">
                  <span>₹{Number(item.pricePerKwh).toFixed(2)} / kWh</span>
                  <span>
                    {item.is24Hours
                      ? 'Open 24 hours'
                      : `${item.openTime} – ${item.closeTime} (${item.timezone})`}
                  </span>
                </div>

                {item.verificationStatus === 'rejected' && item.rejectionReason && (
                  <div className="alert-error">
                    <strong>Rejection reason:</strong> {item.rejectionReason}
                  </div>
                )}

                <div className="actions-row">
                  <button
                    type="button"
                    className="btn-secondary btn-sm"
                    onClick={() => handleEdit(item)}
                  >
                    Edit
                  </button>
                  <button
                    type="button"
                    className="btn-secondary btn-sm"
                    onClick={() => handleToggleActive(item)}
                  >
                    {item.isActive ? 'Pause Listing' : 'Reactivate'}
                  </button>
                </div>
              </article>
            ))}
          </div>
        </section>
      </div>
    </main>
  );
}
