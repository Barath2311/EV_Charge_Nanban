import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { apiFetch } from '../api/client.js';
import LoadingSkeleton from '../components/LoadingSkeleton.jsx';
import RatingPanel from '../components/RatingPanel.jsx';
import SessionPanel from '../components/SessionPanel.jsx';
import { useAuth } from '../context/AuthContext.jsx';
import { getHostTypeLabel, getPlugTypeLabel } from '../utils/labels.js';

function formatIst(iso) {
  return new Date(iso).toLocaleString('en-IN', {
    timeZone: 'Asia/Kolkata',
    dateStyle: 'medium',
    timeStyle: 'short',
  });
}

const UPCOMING_STATUSES = new Set(['confirmed', 'active']);

export default function BookingsPage() {
  const { user } = useAuth();
  const [bookings, setBookings] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [busyId, setBusyId] = useState(null);
  const [confirmCancelId, setConfirmCancelId] = useState(null);
  const [paymentStatusByBooking, setPaymentStatusByBooking] = useState({});
  const [activeTab, setActiveTab] = useState('upcoming'); // 'upcoming' | 'past'

  const isDriver = user?.role === 'driver';
  const endpoint = isDriver ? '/api/bookings/mine' : '/api/bookings/host';

  async function loadBookings() {
    setLoading(true);
    setError('');
    try {
      const data = await apiFetch(endpoint);
      setBookings(data);

      // Check payment status for completed bookings so unpaid ones stay visible in Upcoming.
      const completed = data.filter((b) => b.status === 'completed');
      if (completed.length > 0) {
        const entries = await Promise.all(
          completed.map(async (b) => {
            try {
              const session = await apiFetch(`/api/sessions/by-booking/${b.id}`);
              return [b.id, session?.paymentStatus || 'pending'];
            } catch {
              return [b.id, 'pending'];
            }
          })
        );
        setPaymentStatusByBooking(Object.fromEntries(entries));
      } else {
        setPaymentStatusByBooking({});
      }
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
      setConfirmCancelId(null);
      await loadBookings();
    } catch (err) {
      setError(err.message || 'Could not cancel booking.');
    } finally {
      setBusyId(null);
    }
  }

  function isPaymentDue(booking) {
    return (
      booking.status === 'completed' &&
      paymentStatusByBooking[booking.id] !== 'paid_mock'
    );
  }

  const upcomingBookings = bookings.filter(
    (b) => UPCOMING_STATUSES.has(b.status) || isPaymentDue(b)
  );
  const pastBookings = bookings.filter(
    (b) => !UPCOMING_STATUSES.has(b.status) && !isPaymentDue(b)
  );
  const visibleBookings = activeTab === 'upcoming' ? upcomingBookings : pastBookings;

  return (
    <main className="page-wide">
      <div className="dashboard-header">
        <span className="badge">Bookings</span>
        <h1>{isDriver ? 'My Charging Bookings' : 'Incoming Host Bookings'}</h1>
        <p className="subtitle">
          Booked slots are reserved exclusively for you. Unverified bookings expire automatically{' '}
          <strong>15 minutes</strong> after the start time.
        </p>
      </div>

      {error && <div className="alert-error">{error}</div>}
      {notice && <div className="alert-success">{notice}</div>}

      <div className="filter-tabs" role="tablist" aria-label="Booking groups">
        <button
          type="button"
          role="tab"
          aria-selected={activeTab === 'upcoming'}
          className={`tab-btn ${activeTab === 'upcoming' ? 'tab-active' : ''}`}
          onClick={() => setActiveTab('upcoming')}
        >
          Upcoming ({upcomingBookings.length})
        </button>
        <button
          type="button"
          role="tab"
          aria-selected={activeTab === 'past'}
          className={`tab-btn ${activeTab === 'past' ? 'tab-active' : ''}`}
          onClick={() => setActiveTab('past')}
        >
          Past ({pastBookings.length})
        </button>
      </div>

      <section className="card-wide">
        {loading && <LoadingSkeleton count={3} />}

        {!loading && visibleBookings.length === 0 && (
          <div>
            <p className="subtitle">
              {activeTab === 'upcoming'
                ? 'No upcoming bookings.'
                : 'No past bookings yet.'}
            </p>
            {isDriver && activeTab === 'upcoming' && (
              <div className="actions-row">
                <Link to="/range" className="link-btn">Plan a trip</Link>
                <Link to="/map" className="btn-secondary link-btn">Find chargers</Link>
              </div>
            )}
          </div>
        )}

        {!loading && (
          <div className="listing-stack">
            {visibleBookings.map((b) => {
              const directionsUrl = `https://www.openstreetmap.org/directions?to=${b.latitude},${b.longitude}`;

              return (
                <article key={b.id} className="listing-card">
                  <div className="listing-top">
                    <div>
                      <h3>{b.hostTitle}</h3>
                      <p className="listing-meta">
                        {getHostTypeLabel(b.hostType)} • {b.chargerKw} kW • {getPlugTypeLabel(b.plugType)}
                        {!isDriver && ` • Driver: ${b.driverName}`}
                      </p>
                    </div>
                    <span
                      className={`status-pill ${
                        isPaymentDue(b) ? 'booking-payment-due' : `booking-${b.status}`
                      }`}
                    >
                      {isPaymentDue(b) ? 'Payment due' : b.status}
                    </span>
                  </div>

                  <p className="listing-address">
                    <strong>Address:</strong> {b.displayAddress}
                  </p>

                  <div className="listing-details">
                    <span>
                      {formatIst(b.startTime)} → {formatIst(b.endTime)} (IST)
                    </span>
                    <span>
                      Rate: ₹{Number(b.pricePerKwhSnapshot).toFixed(2)}/kWh • Est. {b.estimatedKwh}{' '}
                      kWh (₹{Number(b.estimatedCost).toFixed(2)})
                    </span>
                  </div>

                  <div className="actions-row">
                    {isDriver && b.addressRevealed && (
                      <a
                        href={directionsUrl}
                        target="_blank"
                        rel="noreferrer"
                        className="btn-secondary btn-sm link-btn"
                      >
                        Directions ↗
                      </a>
                    )}

                    {isDriver && b.status === 'confirmed' && (
                      confirmCancelId === b.id ? (
                        <div className="confirm-cancel-bar">
                          <span>Cancel this booking? The slot will be released.</span>
                          <div className="confirm-cancel-actions">
                            <button
                              type="button"
                              className="btn-danger btn-sm"
                              disabled={busyId === b.id}
                              onClick={() => handleCancel(b)}
                            >
                              {busyId === b.id ? 'Cancelling...' : 'Confirm Cancel'}
                            </button>
                            <button
                              type="button"
                              className="btn-secondary btn-sm"
                              disabled={busyId === b.id}
                              onClick={() => setConfirmCancelId(null)}
                            >
                              Keep Booking
                            </button>
                          </div>
                        </div>
                      ) : (
                        <button
                          type="button"
                          className="btn-danger btn-sm"
                          onClick={() => setConfirmCancelId(b.id)}
                        >
                          Cancel Booking
                        </button>
                      )
                    )}
                  </div>

                  <SessionPanel booking={b} isDriver={isDriver} onChanged={loadBookings} />
                  <RatingPanel booking={b} isDriver={isDriver} />
                </article>
              );
            })}
          </div>
        )}
      </section>
    </main>
  );
}
