import { useEffect, useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { apiFetch } from '../api/client.js';
import { useAuth } from '../context/AuthContext.jsx';
import { getHostTypeLabel, getPlugTypeLabel } from '../utils/labels.js';
import { clearPendingBooking, savePendingBooking } from '../utils/pendingBooking.js';

const DURATIONS = [
  { minutes: 30, label: '30m' },
  { minutes: 60, label: '1h' },
  { minutes: 120, label: '2h' },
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

export default function BookingModal({ host, defaultKwh = 10, initialDraft = null, onClose }) {
  const { user } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();

  const defaultStart = new Date(Date.now() + 30 * 60 * 1000);
  defaultStart.setMinutes(Math.ceil(defaultStart.getMinutes() / 15) * 15, 0, 0);

  const initialDate = initialDraft?.date || (initialDraft?.startLocal?.slice(0, 10) ?? toDateInput(defaultStart));
  const initialTime = initialDraft?.startTime || (initialDraft?.startLocal?.slice(11, 16) ?? toTimeInput(defaultStart));

  const [date, setDate] = useState(initialDate);
  const [startTime, setStartTime] = useState(initialTime);
  const [durationMinutes, setDurationMinutes] = useState(initialDraft?.durationMinutes || 60);
  const [estimatedKwh, setEstimatedKwh] = useState(
    initialDraft?.estimatedKwh != null
      ? String(initialDraft.estimatedKwh)
      : String(Math.max(1, Number(defaultKwh) || 10))
  );
  const [busySlots, setBusySlots] = useState([]);
  const [error, setError] = useState('');
  const [submitting, setSubmitting] = useState(false);

  const hostId = host.hostId || host.id;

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

          <div>
            <span className="field-label">Duration</span>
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
