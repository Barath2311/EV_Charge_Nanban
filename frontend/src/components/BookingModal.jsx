import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { apiFetch } from '../api/client.js';
import { useAuth } from '../context/AuthContext.jsx';

function toLocalDateTimeInput(date) {
  const pad = (n) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

export default function BookingModal({ host, defaultKwh = 10, onClose }) {
  const { user } = useAuth();
  const navigate = useNavigate();

  const defaultStart = new Date(Date.now() + 30 * 60 * 1000);
  defaultStart.setMinutes(Math.ceil(defaultStart.getMinutes() / 15) * 15, 0, 0);
  const defaultEnd = new Date(defaultStart.getTime() + 60 * 60 * 1000);

  const [startLocal, setStartLocal] = useState(toLocalDateTimeInput(defaultStart));
  const [endLocal, setEndLocal] = useState(toLocalDateTimeInput(defaultEnd));
  const [estimatedKwh, setEstimatedKwh] = useState(String(Math.max(1, Number(defaultKwh) || 10)));
  const [busySlots, setBusySlots] = useState([]);
  const [error, setError] = useState('');
  const [submitting, setSubmitting] = useState(false);

  const hostId = host.hostId || host.id;

  useEffect(() => {
    const selectedDate = startLocal.slice(0, 10);
    if (!selectedDate) return;

    apiFetch(`/api/hosts/${hostId}/booked-slots?date=${selectedDate}`)
      .then(setBusySlots)
      .catch(() => setBusySlots([]));
  }, [hostId, startLocal.slice(0, 10)]);

  async function handleSubmit(event) {
    event.preventDefault();
    setError('');

    if (!user) {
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
          startTime: new Date(startLocal).toISOString(),
          endTime: new Date(endLocal).toISOString(),
          estimatedKwh: Number(estimatedKwh),
        }),
      });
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
    <div className="modal-backdrop" role="dialog" aria-modal="true" aria-label="Book charging slot">
      <div className="modal-card">
        <div className="listing-top">
          <div>
            <span className="badge">Book Slot</span>
            <h2>{host.title}</h2>
            <p className="listing-meta">
              {host.hostType} • {host.chargerKw} kW • {host.plugType} • ₹{Number(host.pricePerKwh).toFixed(2)}/kWh
            </p>
          </div>
          <button type="button" className="btn-secondary btn-sm" onClick={onClose}>
            ✕
          </button>
        </div>

        <p className="coords-hint" style={{ marginBottom: '0.75rem' }}>
          Hours:{' '}
          <strong>
            {host.is24Hours ? 'Open 24 hours' : `${host.openTime} – ${host.closeTime} (IST)`}
          </strong>
          . Confirmed bookings expire automatically if OTP is not verified within <strong>15 minutes</strong> of start time.
        </p>

        {busySlots.length > 0 && (
          <div className="busy-box">
            <strong>Already booked on {startLocal.slice(0, 10)}:</strong>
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
              <span>Start time (local)</span>
              <input
                type="datetime-local"
                value={startLocal}
                onChange={(e) => setStartLocal(e.target.value)}
                required
              />
            </label>

            <label>
              <span>End time (local)</span>
              <input
                type="datetime-local"
                value={endLocal}
                onChange={(e) => setEndLocal(e.target.value)}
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

          <div className="status-box">
            <div className="status-row">
              <span className="label">Price snapshot</span>
              <span className="value">₹{Number(host.pricePerKwh).toFixed(2)} / kWh</span>
            </div>
            <div className="status-row">
              <span className="label">Estimated cost</span>
              <span className="value">₹{estimatedCost.toFixed(2)}</span>
            </div>
          </div>

          <div className="actions-row">
            <button type="submit" disabled={submitting}>
              {submitting ? 'Booking...' : 'Confirm Booking'}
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
