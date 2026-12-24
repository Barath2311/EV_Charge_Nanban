import { useEffect, useState } from 'react';
import { apiFetch } from '../api/client.js';

export default function SessionPanel({ booking, isDriver, onChanged }) {
  const [session, setSession] = useState(null);
  const [otpDisplay, setOtpDisplay] = useState(null);
  const [otpInput, setOtpInput] = useState('');
  const [unitsInput, setUnitsInput] = useState(String(booking.estimatedKwh || ''));
  const [disputeReason, setDisputeReason] = useState('');
  const [showDisputeForm, setShowDisputeForm] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [busy, setBusy] = useState(false);

  async function loadSession() {
    if (booking.status !== 'active' && booking.status !== 'completed') {
      return;
    }
    try {
      const data = await apiFetch(`/api/sessions/by-booking/${booking.id}`);
      setSession(data);
    } catch {
      setSession(null);
    }
  }

  useEffect(() => {
    loadSession();
  }, [booking.id, booking.status]);

  async function handleShowOtp() {
    setBusy(true);
    setError('');
    setNotice('');
    try {
      const data = await apiFetch(`/api/bookings/${booking.id}/show-otp`, { method: 'POST' });
      setOtpDisplay(data);
      setNotice('OTP generated! Read this code to your host.');
    } catch (err) {
      setError(err.message || 'Could not generate OTP.');
    } finally {
      setBusy(false);
    }
  }

  async function handleStartSession(event) {
    event.preventDefault();
    setBusy(true);
    setError('');
    setNotice('');
    try {
      const data = await apiFetch('/api/sessions/start', {
        method: 'POST',
        body: JSON.stringify({ bookingId: booking.id, otp: otpInput }),
      });
      setSession(data);
      setOtpInput('');
      setNotice('OTP verified! Charging session started.');
      onChanged();
    } catch (err) {
      setError(err.message || 'Could not start session.');
    } finally {
      setBusy(false);
    }
  }

  async function handleEndSession(event) {
    event.preventDefault();
    setBusy(true);
    setError('');
    setNotice('');
    try {
      const data = await apiFetch(`/api/sessions/${booking.id}/end`, {
        method: 'POST',
        body: JSON.stringify({ unitsKwh: Number(unitsInput) }),
      });
      setSession(data);
      setNotice('Session ended. Waiting for driver to confirm units before MOCK payment.');
      onChanged();
    } catch (err) {
      setError(err.message || 'Could not end session.');
    } finally {
      setBusy(false);
    }
  }

  async function handleConfirmUnits() {
    setBusy(true);
    setError('');
    setNotice('');
    try {
      const data = await apiFetch(`/api/sessions/${booking.id}/confirm-units`, { method: 'POST' });
      setSession(data);
      setShowDisputeForm(false);
      setNotice('Units confirmed. You can now complete the MOCK payment.');
    } catch (err) {
      setError(err.message || 'Could not confirm units.');
    } finally {
      setBusy(false);
    }
  }

  async function handleDisputeSubmit(event) {
    event.preventDefault();
    setBusy(true);
    setError('');
    setNotice('');
    try {
      const data = await apiFetch(`/api/sessions/${booking.id}/dispute-units`, {
        method: 'POST',
        body: JSON.stringify({ reason: disputeReason }),
      });
      setSession(data);
      setShowDisputeForm(false);
      setNotice('Units disputed. MOCK payment is paused until resolved.');
    } catch (err) {
      setError(err.message || 'Could not submit dispute.');
    } finally {
      setBusy(false);
    }
  }

  async function handleMockPayment() {
    setBusy(true);
    setError('');
    setNotice('');
    try {
      const data = await apiFetch(`/api/sessions/${booking.id}/pay-mock`, { method: 'POST' });
      setSession(data);
      setNotice(`MOCK payment recorded (${data.paymentReference}). No real money was charged.`);
      onChanged?.();
    } catch (err) {
      setError(err.message || 'MOCK payment failed.');
    } finally {
      setBusy(false);
    }
  }

  if (booking.status === 'cancelled' || booking.status === 'expired') {
    return null;
  }

  return (
    <div className="session-panel">
      {error && <div className="alert-error">{error}</div>}
      {notice && <div className="alert-success">{notice}</div>}

      {/* CONFIRMED: Driver shows OTP; Host enters OTP */}
      {booking.status === 'confirmed' && isDriver && (
        <div>
          <button type="button" className="btn-sm" disabled={busy} onClick={handleShowOtp}>
            {busy ? 'Generating...' : otpDisplay ? 'Regenerate OTP' : 'Show OTP'}
          </button>
          <span className="coords-hint" style={{ marginLeft: '0.65rem' }}>
            Available from 15 min before start time until 15 min after.
          </span>

          {otpDisplay && (
            <div className="otp-box">
              <span className="label">Your 6-digit start OTP</span>
              <strong className="otp-code">{otpDisplay.otp}</strong>
              <span className="coords-hint">
                Expires at{' '}
                {new Date(otpDisplay.expiresAt).toLocaleTimeString('en-IN', {
                  timeZone: 'Asia/Kolkata',
                  hour: '2-digit',
                  minute: '2-digit',
                })}{' '}
                IST • Single-use start code
              </span>
            </div>
          )}
        </div>
      )}

      {booking.status === 'confirmed' && !isDriver && (
        <form onSubmit={handleStartSession} className="inline-form">
          <input
            type="text"
            inputMode="numeric"
            pattern="\d{6}"
            maxLength={6}
            placeholder="Enter 6-digit OTP"
            value={otpInput}
            onChange={(e) => setOtpInput(e.target.value.replace(/\D/g, '').slice(0, 6))}
            required
          />
          <button type="submit" className="btn-sm" disabled={busy || otpInput.length !== 6}>
            {busy ? 'Verifying...' : 'Verify OTP & Start'}
          </button>
        </form>
      )}

      {/* ACTIVE: Host enters units_kwh to end session */}
      {booking.status === 'active' && !isDriver && (
        <form onSubmit={handleEndSession} className="inline-form">
          <input
            type="number"
            step="0.01"
            min="0"
            max="500"
            placeholder="Units (kWh)"
            value={unitsInput}
            onChange={(e) => setUnitsInput(e.target.value)}
            required
          />
          <button type="submit" className="btn-sm" disabled={busy}>
            {busy ? 'Ending...' : 'End Session & Submit Units'}
          </button>
        </form>
      )}

      {booking.status === 'active' && isDriver && (
        <p className="coords-hint">Charging session is currently active. Waiting for host to end session and enter meter units.</p>
      )}

      {/* COMPLETED: Session summary, warning, confirm/dispute, MOCK payment */}
      {session && session.endedAt && (
        <div className="status-box" style={{ marginTop: '0.75rem' }}>
          <div className="status-row">
            <span className="label">Units entered</span>
            <span className="value">{session.unitsKwh} kWh</span>
          </div>
          <div className="status-row">
            <span className="label">Duration / Max theoretical</span>
            <span className="value">
              {session.durationMinutes} min / {session.theoreticalMaxKwh} kWh max
            </span>
          </div>
          <div className="status-row">
            <span className="label">Locked rate</span>
            <span className="value">₹{Number(session.unitPriceSnapshot).toFixed(2)} / kWh</span>
          </div>
          <div className="status-row">
            <span className="label">Total cost</span>
            <span className="value">₹{Number(session.totalCost).toFixed(2)}</span>
          </div>
          <div className="status-row">
            <span className="label">Driver unit verification</span>
            <span className="value" style={{ textTransform: 'uppercase' }}>
              {session.driverConfirmationStatus}
            </span>
          </div>
          <div className="status-row">
            <span className="label">Payment ({session.paymentMode})</span>
            <span className={`value ${session.paymentStatus === 'paid_mock' ? 'ok' : ''}`}>
              {session.paymentStatus === 'paid_mock'
                ? `PAID (MOCK) • ${session.paymentReference}`
                : 'PENDING'}
            </span>
          </div>

          {session.exceedsTheoreticalMax && (
            <div className="alert-warn" style={{ marginTop: '0.75rem', marginBottom: 0 }}>
              <strong>Warning:</strong> {session.warningMessage}
            </div>
          )}

          {session.driverConfirmationStatus === 'disputed' && session.disputeReason && (
            <div className="alert-error" style={{ marginTop: '0.75rem', marginBottom: 0 }}>
              <strong>Dispute reason:</strong> {session.disputeReason}
            </div>
          )}

          {isDriver && session.paymentStatus !== 'paid_mock' && (
            <div className="actions-row" style={{ marginTop: '0.85rem' }}>
              {session.driverConfirmationStatus !== 'confirmed' && (
                <>
                  <button type="button" className="btn-sm" disabled={busy} onClick={handleConfirmUnits}>
                    Confirm Units
                  </button>
                  <button
                    type="button"
                    className="btn-danger btn-sm"
                    disabled={busy}
                    onClick={() => setShowDisputeForm((v) => !v)}
                  >
                    Dispute Units
                  </button>
                </>
              )}

              {session.driverConfirmationStatus === 'confirmed' && (
                <button type="button" className="btn-sm" disabled={busy} onClick={handleMockPayment}>
                  {busy ? 'Processing...' : `Pay ₹${Number(session.totalCost).toFixed(2)} (MOCK — No Real Money)`}
                </button>
              )}
            </div>
          )}

          {showDisputeForm && (
            <form onSubmit={handleDisputeSubmit} className="reject-box form">
              <label>
                <span>Why are you disputing these units?</span>
                <textarea
                  rows={2}
                  minLength={5}
                  maxLength={500}
                  value={disputeReason}
                  onChange={(e) => setDisputeReason(e.target.value)}
                  placeholder="e.g., Car battery only gained 8 kWh according to my vehicle app."
                  required
                />
              </label>
              <div className="actions-row">
                <button type="submit" className="btn-danger btn-sm" disabled={busy}>
                  Submit Dispute
                </button>
                <button
                  type="button"
                  className="btn-secondary btn-sm"
                  onClick={() => setShowDisputeForm(false)}
                >
                  Cancel
                </button>
              </div>
            </form>
          )}
        </div>
      )}
    </div>
  );
}
