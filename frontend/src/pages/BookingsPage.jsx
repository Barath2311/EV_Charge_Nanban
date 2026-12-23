import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { apiFetch } from '../api/client.js';
import RatingPanel from '../components/RatingPanel.jsx';
import SessionPanel from '../components/SessionPanel.jsx';
import { useAuth } from '../context/AuthContext.jsx';

function formatIst(iso) {
  return new Date(iso).toLocaleString('en-IN', {
    timeZone: 'Asia/Kolkata',
    dateStyle: 'medium',
    timeStyle: 'short',
  });
}

export default function BookingsPage() {
  const { user } = useAuth();
  const [bookings, setBookings] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [busyId, setBusyId] = useState(null);

  const isDriver = user?.role === 'driver';
  const endpoint = isDriver ? '/api/bookings/mine' : '/api/bookings/host';

  async function loadBookings() {
    setLoading(true);
    setError('');
    try {
      const data = await apiFetch(endpoint);
      setBookings(data);
    } catch (err) {
      setError(err.message || 'Could not load bookings.');
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    loadBookings();
  }, [endpoint]);

  async function handleCancel(booking) {
    setBusyId(booking.id);
    setError('');
    setNotice('');
    try {
      await apiFetch(`/api/bookings/${booking.id}/cancel`, { method: 'POST' });
      setNotice('Booking cancelled. The slot is now free for other drivers.');
      await loadBookings();
    } catch (err) {
      setError(err.message || 'Could not cancel booking.');
    } finally {
      setBusyId(null);
    }
  }

  return (
    <main className="page-wide">
      <div className="dashboard-header">
        <span className="badge">Bookings • Phase 7</span>
        <h1>{isDriver ? 'My Charging Bookings' : 'Incoming Host Bookings'}</h1>
        <p className="subtitle">
          Double-booking is prevented at the <strong>PostgreSQL level</strong> using an{' '}
          <code>EXCLUDE USING gist</code> constraint with half-open <code>[)</code> ranges.
          Unverified bookings automatically expire <strong>15 minutes</strong> after start time.
        </p>
      </div>

      {error && <div className="alert-error">{error}</div>}
      {notice && <div className="alert-success">{notice}</div>}

      <section className="card-wide">
        {loading && <p className="label">Loading bookings...</p>}

        {!loading && bookings.length === 0 && (
          <div>
            <p className="subtitle">No bookings yet.</p>
            {isDriver && (
              <div className="actions-row">
                <Link to="/range" className="link-btn">Find Reachable Hosts</Link>
                <Link to="/map" className="btn-secondary link-btn">Explore Map</Link>
              </div>
            )}
          </div>
        )}

        <div className="listing-stack">
          {bookings.map((b) => (
            <article key={b.id} className="listing-card">
              <div className="listing-top">
                <div>
                  <h3>{b.hostTitle}</h3>
                  <p className="listing-meta">
                    {b.hostType} • {b.chargerKw} kW • {b.plugType}
                    {!isDriver && ` • Driver: ${b.driverName}`}
                  </p>
                </div>
                <span className={`status-pill booking-${b.status}`}>{b.status}</span>
              </div>

              <p className="listing-address">
                <strong>Address:</strong> {b.displayAddress}
              </p>

              <div className="listing-details">
                <span>
                  {formatIst(b.startTime)} → {formatIst(b.endTime)} (IST)
                </span>
                <span>
                  Snapshot: ₹{Number(b.pricePerKwhSnapshot).toFixed(2)}/kWh • Est. {b.estimatedKwh}{' '}
                  kWh (₹{Number(b.estimatedCost).toFixed(2)})
                </span>
              </div>

              {isDriver && b.status === 'confirmed' && (
                <div className="actions-row">
                  <button
                    type="button"
                    className="btn-danger btn-sm"
                    disabled={busyId === b.id}
                    onClick={() => handleCancel(b)}
                  >
                    {busyId === b.id ? 'Cancelling...' : 'Cancel Booking'}
                  </button>
                </div>
              )}

              <SessionPanel booking={b} isDriver={isDriver} onChanged={loadBookings} />
              <RatingPanel booking={b} isDriver={isDriver} />
            </article>
          ))}
        </div>
      </section>
    </main>
  );
}
