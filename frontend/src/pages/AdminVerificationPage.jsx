import { useEffect, useState } from 'react';
import { apiFetch } from '../api/client.js';
import LoadingSkeleton from '../components/LoadingSkeleton.jsx';
import { getHostTypeLabel, getPlugTypeLabel } from '../utils/labels.js';

const TABS = [
  { key: 'pending', label: 'Pending' },
  { key: 'verified', label: 'Verified' },
  { key: 'rejected', label: 'Rejected' },
  { key: 'all', label: 'All' },
];

export default function AdminVerificationPage() {
  const [statusFilter, setStatusFilter] = useState('pending');
  const [summary, setSummary] = useState({ pending: 0, verified: 0, rejected: 0, total: 0 });
  const [listings, setListings] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [rejectingId, setRejectingId] = useState(null);
  const [rejectReason, setRejectReason] = useState('');
  const [busyId, setBusyId] = useState(null);

  async function loadData(activeStatus = statusFilter) {
    setLoading(true);
    setError('');
    try {
      const [summaryData, listData] = await Promise.all([
        apiFetch('/api/admin/hosts/summary'),
        apiFetch(`/api/admin/hosts?status=${encodeURIComponent(activeStatus)}`),
      ]);
      setSummary(summaryData);
      setListings(listData);
    } catch (err) {
      setError(err.message || 'Could not load host listings.');
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    loadData(statusFilter);
  }, [statusFilter]);

  async function handleApprove(listing) {
    setBusyId(listing.id);
    setError('');
    setNotice('');
    try {
      await apiFetch(`/api/admin/hosts/${listing.id}/approve`, { method: 'POST' });
      setNotice(`Approved "${listing.title}". It is now visible to drivers in search.`);
      setRejectingId(null);
      setRejectReason('');
      await loadData(statusFilter);
    } catch (err) {
      setError(err.message || 'Failed to approve listing.');
    } finally {
      setBusyId(null);
    }
  }

  async function handleRejectSubmit(event, listing) {
    event.preventDefault();
    setBusyId(listing.id);
    setError('');
    setNotice('');
    try {
      await apiFetch(`/api/admin/hosts/${listing.id}/reject`, {
        method: 'POST',
        body: JSON.stringify({ reason: rejectReason }),
      });
      setNotice(`Rejected "${listing.title}". The host will see your reason in their dashboard.`);
      setRejectingId(null);
      setRejectReason('');
      await loadData(statusFilter);
    } catch (err) {
      setError(err.message || 'Failed to reject listing.');
    } finally {
      setBusyId(null);
    }
  }

  return (
    <main className="page-wide">
      <div className="dashboard-header">
        <span className="badge">Admin Review</span>
        <h1>Host Verification Queue</h1>
        <p className="subtitle">
          Only <strong>verified</strong> and <strong>active</strong> listings appear in public
          driver search. Pending listings are ordered oldest-first for fair review.
        </p>
      </div>

      <div className="summary-grid">
        <div className="summary-card">
          <span className="label">Pending</span>
          <strong className="summary-num warn">{summary.pending}</strong>
        </div>
        <div className="summary-card">
          <span className="label">Verified</span>
          <strong className="summary-num ok">{summary.verified}</strong>
        </div>
        <div className="summary-card">
          <span className="label">Rejected</span>
          <strong className="summary-num error">{summary.rejected}</strong>
        </div>
        <div className="summary-card">
          <span className="label">Total Listings</span>
          <strong className="summary-num">{summary.total}</strong>
        </div>
      </div>

      <div className="filter-tabs" role="tablist" aria-label="Filter listings by verification status">
        {TABS.map((tab) => (
          <button
            key={tab.key}
            type="button"
            className={`tab-btn ${statusFilter === tab.key ? 'tab-active' : ''}`}
            onClick={() => {
              setStatusFilter(tab.key);
              setRejectingId(null);
              setRejectReason('');
            }}
          >
            {tab.label}
          </button>
        ))}
      </div>

      {error && <div className="alert-error">{error}</div>}
      {notice && <div className="alert-success">{notice}</div>}

      <section className="card-wide">
        {loading && <LoadingSkeleton count={3} />}

        {!loading && listings.length === 0 && (
          <p className="subtitle">No listings with status &ldquo;{statusFilter}&rdquo;.</p>
        )}

        <div className="listing-stack">
          {listings.map((item) => {
            const osmUrl = `https://www.openstreetmap.org/?mlat=${item.latitude}&mlon=${item.longitude}#map=16/${item.latitude}/${item.longitude}`;
            const isRejecting = rejectingId === item.id;

            return (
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

                <p className="listing-address">
                  <strong>Address:</strong> {item.addressLine}
                </p>

                <div className="listing-details">
                  <span>
                    Owner: {item.ownerName} ({item.ownerEmail})
                  </span>
                  <span>₹{Number(item.pricePerKwh).toFixed(2)} / kWh</span>
                </div>

                <div className="listing-details listing-subrow">
                  <span>
                    {item.is24Hours
                      ? 'Open 24 hours'
                      : `${item.openTime} – ${item.closeTime} (${item.timezone})`}
                  </span>
                  <a href={osmUrl} target="_blank" rel="noreferrer" className="map-ext-link">
                    Verify pin ({item.latitude.toFixed(4)}, {item.longitude.toFixed(4)}) ↗
                  </a>
                </div>

                {item.description && <p className="listing-notes">{item.description}</p>}

                {item.verificationStatus === 'rejected' && item.rejectionReason && (
                  <div className="alert-error">
                    <strong>Rejection reason:</strong> {item.rejectionReason}
                  </div>
                )}

                <div className="actions-row">
                  {item.verificationStatus !== 'verified' && (
                    <button
                      type="button"
                      className="btn-sm"
                      disabled={busyId === item.id}
                      onClick={() => handleApprove(item)}
                    >
                      {busyId === item.id ? 'Saving...' : 'Approve'}
                    </button>
                  )}

                  {!isRejecting && (
                    <button
                      type="button"
                      className="btn-danger btn-sm"
                      disabled={busyId === item.id}
                      onClick={() => {
                        setRejectingId(item.id);
                        setRejectReason(item.rejectionReason || '');
                      }}
                    >
                      {item.verificationStatus === 'verified' ? 'Revoke / Reject' : 'Reject'}
                    </button>
                  )}
                </div>

                {isRejecting && (
                  <form
                    onSubmit={(e) => handleRejectSubmit(e, item)}
                    className="reject-box form"
                  >
                    <label>
                      <span>Reason for rejection (shown to host)</span>
                      <textarea
                        rows={2}
                        value={rejectReason}
                        onChange={(e) => setRejectReason(e.target.value)}
                        placeholder="e.g., Pin does not match the street address provided."
                        minLength={5}
                        maxLength={500}
                        required
                      />
                    </label>
                    <div className="actions-row">
                      <button
                        type="submit"
                        className="btn-danger btn-sm"
                        disabled={busyId === item.id}
                      >
                        Confirm Reject
                      </button>
                      <button
                        type="button"
                        className="btn-secondary btn-sm"
                        onClick={() => {
                          setRejectingId(null);
                          setRejectReason('');
                        }}
                      >
                        Cancel
                      </button>
                    </div>
                  </form>
                )}
              </article>
            );
          })}
        </div>
      </section>
    </main>
  );
}
