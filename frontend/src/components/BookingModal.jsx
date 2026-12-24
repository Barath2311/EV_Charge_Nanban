import { useEffect, useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { apiFetch } from '../api/client.js';
import { useAuth } from '../context/AuthContext.jsx';
import { getHostTypeLabel, getPlugTypeLabel } from '../utils/labels.js';
import { clearPendingBooking, savePendingBooking } from '../utils/pendingBooking.js';

const MAX_DURATION_MINUTES = 480; // 8 hours
const DURATIONS = [
  { minutes: 30, label: '30m' },
  { minutes: 60, label: '1h' },
  { minutes: 120, label: '2h' },
  { minutes: 240, label: '4h' },
  { minutes: 480, label: '8h' },
];

function pad(n) {
  return String(n).padStart(2, '0');
}

function toDateInput(date) {
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

function toTimeInput(date) {
  return `${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

function parseMinutes(hhmm) {
  if (!hhmm || !hhmm.includes(':')) return null;
  const [h, m] = hhmm.split(':').map(Number);
  if (!Number.isFinite(h) || !Number.isFinite(m)) return null;
  return h * 60 + m;
}

function formatDuration(minutes) {
  const h = Math.floor(minutes / 60);
  const m = minutes % 60;
  if (h > 0 && m > 0) return `${h}h ${m}m`;
  if (h > 0) return `${h}h`;
  return `${m}m`;
}

function computeSuggestedDurationMinutes(kwh, chargerKw) {
  const energy = Number(kwh);
  const power = Number(chargerKw);
  if (!Number.isFinite(energy) || energy <= 0 || !Number.isFinite(power) || power <= 0) {
    return { rawMinutes: 60, suggestedMinutes: 60, exceedsMax: false };
  }

  // Matches the backend formula: kWh / (charger_kW * 0.9).
  const rawMinutes = Math.ceil((energy / (power * 0.9)) * 60);
  const roundedUpTo30 = Math.ceil(rawMinutes / 30) * 30;
  const clamped = Math.min(MAX_DURATION_MINUTES, Math.max(30, roundedUpTo30));
  return { rawMinutes, suggestedMinutes: clamped, exceedsMax: rawMinutes > MAX_DURATION_MINUTES };
}

function computeDefaultStartInHostHours(host, durationMinutes) {
  const candidate = new Date(Date.now() + 30 * 60 * 1000);
  candidate.setMinutes(Math.ceil(candidate.getMinutes() / 15) * 15, 0, 0);

  if (host.is24Hours) {
    return candidate;
  }

  const openMin = parseMinutes(host.openTime);
  const closeMin = parseMinutes(host.closeTime);
  if (openMin === null || closeMin === null || openMin === closeMin) {
    return candidate;
  }

  const currentMin = candidate.getHours() * 60 + candidate.getMinutes();

  if (openMin < closeMin) {
    // Daytime schedule (e.g., 08:00 - 22:00).
    const fitsToday = currentMin >= openMin && currentMin + durationMinutes <= closeMin;
    if (fitsToday) {
      return candidate;
    }

    const result = new Date(candidate);
    if (currentMin >= openMin) {
      result.setDate(result.getDate() + 1);
    }
    result.setHours(Math.floor(openMin / 60), openMin % 60, 0, 0);
    return result;
  }

  // Overnight schedule (e.g., 22:00 - 06:00).
  const inLateHalf = currentMin >= openMin;
  const inEarlyHalf = currentMin < closeMin && currentMin + durationMinutes <= closeMin;
  if (inLateHalf || inEarlyHalf) {
    return candidate;
  }

  const result = new Date(candidate);
  result.setHours(Math.floor(openMin / 60), openMin % 60, 0, 0);
  return result;
}

export default function BookingModal({ host, defaultKwh = 10, initialDraft = null, onClose }) {
  const { user } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();

  const initialKwh =
    initialDraft?.estimatedKwh != null
      ? String(initialDraft.estimatedKwh)
      : String(Math.max(1, Number(defaultKwh) || 10));

  const initialSuggestion = computeSuggestedDurationMinutes(initialKwh, host.chargerKw);
  const initialDuration = initialDraft?.durationMinutes || initialSuggestion.suggestedMinutes;
  const defaultStart = computeDefaultStartInHostHours(host, initialDuration);

  const initialDate =
    initialDraft?.date || (initialDraft?.startLocal?.slice(0, 10) ?? toDateInput(defaultStart));
  const initialTime =
    initialDraft?.startTime || (initialDraft?.startLocal?.slice(11, 16) ?? toTimeInput(defaultStart));

  const [date, setDate] = useState(initialDate);
  const [startTime, setStartTime] = useState(initialTime);
  const [durationMinutes, setDurationMinutes] = useState(initialDuration);
  const [estimatedKwh, setEstimatedKwh] = useState(initialKwh);
  const [busySlots, setBusySlots] = useState([]);
  const [error, setError] = useState('');
  const [submitting, setSubmitting] = useState(false);

  const hostId = host.hostId || host.id;
  const suggestion = computeSuggestedDurationMinutes(estimatedKwh, host.chargerKw);

  // Close modal with Escape key.
  useEffect(() => {
    function handleKeyDown(event) {
      if (event.key === 'Escape') {
        onClose();
      }
    }
    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [onClose]);

  useEffect(() => {
    if (!date) return;
    apiFetch(`/api/hosts/${hostId}/booked-slots?date=${date}`)
      .then(setBusySlots)
      .catch(() => setBusySlots([]));
  }, [hostId, date]);

  const startDateObj = new Date(`${date}T${startTime}:00`);
  const endDateObj = new Date(startDateObj.getTime() + durationMinutes * 60 * 1000);
  const validDates = !Number.isNaN(startDateObj.getTime()) && !Number.isNaN(endDateObj.getTime());

  async function handleSubmit(event) {
    event.preventDefault();
    setError('');

    if (!validDates) {
      setError('Please pick a valid date and start time.');
      return;
    }

    if (!user) {
      savePendingBooking({
        host,
        date,
        startTime,
        durationMinutes,
        estimatedKwh,
        returnPath: location.pathname,
      });
      navigate('/login');
      return;
    }

    if (user.role !== 'driver') {
      setError('Only Driver accounts can book charging slots.');
      return;
    }

    setSubmitting(true);
    try {
      await apiFetch('/api/bookings', {
        method: 'POST',
        body: JSON.stringify({
          hostListingId: hostId,
          startTime: startDateObj.toISOString(),
          endTime: endDateObj.toISOString(),
          estimatedKwh: Number(estimatedKwh),
        }),
      });
      clearPendingBooking();
      onClose();
      navigate('/bookings');
    } catch (err) {
      setError(err.message || 'Could not create booking.');
    } finally {
      setSubmitting(false);
    }
  }

  const estimatedCost = (Number(estimatedKwh) || 0) * Number(host.pricePerKwh || 0);

  return (
    <div
      className="modal-backdrop"
      role="dialog"
      aria-modal="true"
      aria-label="Book charging slot"
      onClick={(e) => {
        if (e.target === e.currentTarget) onClose();
      }}
    >
      <div className="modal-card">
        <div className="listing-top">
          <div>
            <span className="badge">Book Slot</span>
            <h2>{host.title}</h2>
            <p className="listing-meta">
              {getHostTypeLabel(host.hostType)} • {host.chargerKw} kW • {getPlugTypeLabel(host.plugType)} • ₹{Number(host.pricePerKwh).toFixed(2)}/kWh
            </p>
          </div>
          <button
            type="button"
            className="btn-secondary btn-sm"
            aria-label="Close booking dialog"
            onClick={onClose}
          >
            ✕
          </button>
        </div>

        <p className="coords-hint" style={{ marginBottom: '0.75rem' }}>
          Hours:{' '}
          <strong>
            {host.is24Hours ? 'Open 24 hours' : `${host.openTime} – ${host.closeTime} (IST)`}
          </strong>
          . Confirmed bookings expire automatically if the start code is not verified within{' '}
          <strong>15 minutes</strong> of start time.
        </p>

        {busySlots.length > 0 && (
          <div className="busy-box">
            <strong>Already booked on {date}:</strong>
            <ul>
              {busySlots.map((slot, idx) => (
                <li key={idx}>
                  {new Date(slot.startTime).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}
                  {' – '}
                  {new Date(slot.endTime).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}
                  {' '}({slot.status})
                </li>
              ))}
            </ul>
          </div>
        )}

        {error && <div className="alert-error">{error}</div>}

        <form onSubmit={handleSubmit} className="form">
          <div className="form-row">
            <label>
              <span>Date</span>
              <input
                type="date"
                value={date}
                onChange={(e) => setDate(e.target.value)}
                required
              />
            </label>

            <label>
              <span>Start time</span>
              <input
                type="time"
                value={startTime}
                onChange={(e) => setStartTime(e.target.value)}
                required
              />
            </label>
          </div>

          <label>
            <span>Estimated energy (kWh)</span>
            <input
              type="number"
              step="0.5"
              min="0"
              max="300"
              value={estimatedKwh}
              onChange={(e) => setEstimatedKwh(e.target.value)}
              required
            />
          </label>

          <div>
            <span className="field-label">Duration (up to 8h)</span>
            <div className="duration-group" role="group" aria-label="Booking duration">
              {DURATIONS.map((d) => (
                <button
                  key={d.minutes}
                  type="button"
                  className={`tab-btn ${durationMinutes === d.minutes ? 'tab-active' : ''}`}
                  onClick={() => setDurationMinutes(d.minutes)}
                >
                  {d.label}
                </button>
              ))}
            </div>
            <p className="coords-hint">
              Suggested: <strong>{formatDuration(suggestion.rawMinutes)}</strong> for {estimatedKwh || 0} kWh at {host.chargerKw} kW
              {durationMinutes !== suggestion.suggestedMinutes && (
                <>
                  {' '}
                  <button
                    type="button"
                    className="btn-link-inline"
                    onClick={() => setDurationMinutes(suggestion.suggestedMinutes)}
                  >
                    Use {formatDuration(suggestion.suggestedMinutes)}
                  </button>
                </>
              )}
            </p>
            {suggestion.exceedsMax && (
              <p className="warn" style={{ fontSize: '0.82rem', margin: '0.25rem 0 0' }}>
                Full estimate exceeds 8h — capped at 8h per single booking.
              </p>
            )}
            {validDates && (
              <p className="coords-hint">
                Ends at{' '}
                <strong>
                  {endDateObj.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}
                </strong>{' '}
                ({endDateObj.toLocaleDateString()})
              </p>
            )}
          </div>

          <div className="status-box">
            <div className="status-row">
              <span className="label">Locked rate</span>
              <span className="value">₹{Number(host.pricePerKwh).toFixed(2)} / kWh</span>
            </div>
            <div className="status-row">
              <span className="label">Estimated cost</span>
              <span className="value">₹{estimatedCost.toFixed(2)}</span>
            </div>
          </div>

          <div className="actions-row">
            <button type="submit" disabled={submitting}>
              {submitting ? 'Booking...' : user ? 'Confirm Booking' : 'Login to Book'}
            </button>
            <button type="button" className="btn-secondary" onClick={onClose}>
              Cancel
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}
