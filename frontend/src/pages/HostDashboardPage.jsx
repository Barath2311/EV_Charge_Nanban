import { useEffect, useState } from 'react';
import { apiFetch } from '../api/client.js';
import LoadingSkeleton from '../components/LoadingSkeleton.jsx';
import LocationPickerMap from '../components/LocationPickerMap.jsx';
import {
  getHostTypeLabel,
  getPlugTypeLabel,
  HOST_TYPE_FORM_OPTIONS,
  PLUG_TYPE_FORM_OPTIONS,
} from '../utils/labels.js';
import { COIMBATORE_COORDS, getUserLocation } from '../utils/location.js';

const INITIAL_FORM = {
  title: '',
  hostType: 'home',
  description: '',
  addressLine: '',
  city: 'Coimbatore',
  latitude: COIMBATORE_COORDS.lat,
  longitude: COIMBATORE_COORDS.lon,
  chargerKw: '7.4',
  plugType: 'type2',
  pricePerKwh: '15',
  is24Hours: false,
  openTime: '08:00',
  closeTime: '22:00',
  timezone: 'Asia/Kolkata',
};

const FORM_STEPS = [
  { number: 1, label: 'Details' },
  { number: 2, label: 'Location' },
  { number: 3, label: 'Price & Timing' },
];

export default function HostDashboardPage() {
  const [listings, setListings] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [editingId, setEditingId] = useState(null);
  const [form, setForm] = useState(INITIAL_FORM);
  const [submitting, setSubmitting] = useState(false);
  const [activeTab, setActiveTab] = useState('listings'); // 'listings' | 'form'
  const [formStep, setFormStep] = useState(1);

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
    let cancelled = false;
    getUserLocation().then((loc) => {
      if (cancelled || !loc.fromGeolocation) return;
      setForm((prev) =>
        prev.latitude === COIMBATORE_COORDS.lat && prev.longitude === COIMBATORE_COORDS.lon && !prev.title
          ? { ...prev, latitude: loc.lat, longitude: loc.lon }
          : prev
      );
    });
    return () => {
      cancelled = true;
    };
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
    setFormStep(1);
    setActiveTab('form');
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  function handleReset() {
    setEditingId(null);
    setForm(INITIAL_FORM);
    setFormStep(1);
    setError('');
    setActiveTab('listings');
  }

  function validateStep(step) {
    if (step === 1) {
      if (form.title.trim().length < 3) {
        return 'Listing title must be at least 3 characters.';
      }
      if (!Number(form.chargerKw) || Number(form.chargerKw) <= 0) {
        return 'Charger speed must be greater than 0 kW.';
      }
    }
    if (step === 2) {
      if (form.addressLine.trim().length < 5) {
        return 'Please enter an exact address (at least 5 characters).';
      }
      if (form.city.trim().length < 2) {
        return 'Please enter a city name.';
      }
    }
    return null;
  }

  function handleNextStep() {
    const message = validateStep(formStep);
    if (message) {
      setError(message);
      return;
    }
    setError('');
    setFormStep((prev) => Math.min(3, prev + 1));
  }

  async function handleSubmit(event) {
    event.preventDefault();
    if (formStep < 3) {
      handleNextStep();
      return;
    }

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
        <span className="badge">Host Dashboard</span>
        <h1>Manage Your Chargers</h1>
        <p className="subtitle">
          All new listings start as <strong>pending</strong> until verified by an Admin. For{' '}
          <strong>home</strong> hosts, only an approximate pin will be shown publicly until a
          booking is confirmed.
        </p>
      </div>

      {error && <div className="alert-error">{error}</div>}
      {notice && <div className="alert-success">{notice}</div>}

      <div className="filter-tabs" role="tablist" aria-label="Host dashboard sections">
        <button
          type="button"
          role="tab"
          aria-selected={activeTab === 'listings'}
          className={`tab-btn ${activeTab === 'listings' ? 'tab-active' : ''}`}
          onClick={() => setActiveTab('listings')}
        >
          My Listings ({listings.length})
        </button>
        <button
          type="button"
          role="tab"
          aria-selected={activeTab === 'form'}
          className={`tab-btn ${activeTab === 'form' ? 'tab-active' : ''}`}
          onClick={() => {
            setError('');
            setActiveTab('form');
          }}
        >
          {editingId ? 'Edit Charger' : 'Add Charger'}
        </button>
      </div>

      {activeTab === 'form' && (
        <section className="card-wide host-form-panel">
          <h2>{editingId ? 'Edit Charger Listing' : 'Add a New Charger'}</h2>

          <ol className="stepper" aria-label="Form progress">
            {FORM_STEPS.map((step) => (
              <li
                key={step.number}
                className={`stepper-item ${
                  formStep === step.number
                    ? 'stepper-active'
                    : formStep > step.number
                      ? 'stepper-done'
                      : ''
                }`}
              >
                <span className="stepper-num">{formStep > step.number ? '✓' : step.number}</span>
                <span>{step.label}</span>
              </li>
            ))}
          </ol>

          <form onSubmit={handleSubmit} className="form">
            {formStep === 1 && (
              <>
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
                      {HOST_TYPE_FORM_OPTIONS.map((type) => (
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
                      {PLUG_TYPE_FORM_OPTIONS.map((plug) => (
                        <option key={plug.value} value={plug.value}>
                          {plug.label}
                        </option>
                      ))}
                    </select>
                  </label>
                </div>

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
                  <span>Notes / description (optional)</span>
                  <textarea
                    rows={3}
                    value={form.description}
                    onChange={(e) => updateField('description', e.target.value)}
                    placeholder="Parking instructions, restroom/cafe availability, gate info..."
                    maxLength={1000}
                  />
                </label>
              </>
            )}

            {formStep === 2 && (
              <>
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
              </>
            )}

            {formStep === 3 && (
              <>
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

                <div className="status-box">
                  <div className="status-row">
                    <span className="label">Charger</span>
                    <span className="value">
                      {form.title} ({getHostTypeLabel(form.hostType)})
                    </span>
                  </div>
                  <div className="status-row">
                    <span className="label">Speed &amp; plug</span>
                    <span className="value">
                      {form.chargerKw} kW • {getPlugTypeLabel(form.plugType)}
                    </span>
                  </div>
                  <div className="status-row">
                    <span className="label">Location</span>
                    <span className="value">{form.city}</span>
                  </div>
                </div>
              </>
            )}

            <div className="actions-row">
              {formStep > 1 && (
                <button
                  type="button"
                  className="btn-secondary"
                  onClick={() => {
                    setError('');
                    setFormStep((prev) => prev - 1);
                  }}
                >
                  Back
                </button>
              )}

              {formStep < 3 ? (
                <button key="next-step-btn" type="button" onClick={handleNextStep}>
                  Next step
                </button>
              ) : (
                <button key="submit-listing-btn" type="submit" disabled={submitting}>
                  {submitting
                    ? 'Saving...'
                    : editingId
                      ? 'Save Changes'
                      : 'Submit Listing'}
                </button>
              )}

              <button type="button" className="btn-secondary" onClick={handleReset}>
                {editingId ? 'Cancel Edit' : 'Cancel'}
              </button>
            </div>
          </form>
        </section>
      )}

      {activeTab === 'listings' && (
        <section className="card-wide">
          <h2>My Listings ({listings.length})</h2>

          {loading && <LoadingSkeleton count={2} />}

          {!loading && listings.length === 0 && (
            <div>
              <p className="subtitle">No chargers listed yet. Add your first charger to get started.</p>
              <button type="button" className="btn-sm" onClick={() => setActiveTab('form')}>
                Add Charger
              </button>
            </div>
          )}

          {!loading && (
            <div className="listing-stack">
              {listings.map((item) => (
                <article key={item.id} className="listing-card">
                  <div className="listing-top">
                    <div>
                      <h3>{item.title}</h3>
                      <p className="listing-meta">
                        {getHostTypeLabel(item.hostType)} • {item.city} • {item.chargerKw} kW • {getPlugTypeLabel(item.plugType)}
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
          )}
        </section>
      )}
    </main>
  );
}
