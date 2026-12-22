import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { apiFetch } from '../api/client.js';
import { useAuth } from '../context/AuthContext.jsx';

export default function HomePage() {
  const { user } = useAuth();
  const [health, setHealth] = useState(null);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(true);

  async function checkHealth() {
    setLoading(true);
    setError('');
    try {
      const data = await apiFetch('/api/health');
      setHealth(data);
    } catch (err) {
      setHealth(null);
      setError(err.message || 'Unable to reach API');
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    checkHealth();
  }, []);

  return (
    <main className="page">
      <section className="card">
        <span className="badge">Phase 1 • Auth &amp; Role-Based Access</span>
        <h1>ChargeNanban</h1>
        <p className="subtitle">
          Community EV charger-sharing platform. Authentication uses a JWT stored in an{' '}
          <code>HttpOnly</code> cookie.
        </p>

        <div className="status-box">
          {loading && <p className="label">Checking API health...</p>}

          {!loading && error && (
            <div className="status-row">
              <span className="label">API Status</span>
              <span className="value error">Unreachable ({error})</span>
            </div>
          )}

          {!loading && health && (
            <>
              <div className="status-row">
                <span className="label">API Status</span>
                <span className={`value ${health.status === 'ok' ? 'ok' : 'warn'}`}>
                  {health.status}
                </span>
              </div>
              <div className="status-row">
                <span className="label">Database</span>
                <span className={`value ${health.database === 'connected' ? 'ok' : 'error'}`}>
                  {health.database}
                </span>
              </div>
              <div className="status-row">
                <span className="label">PostGIS</span>
                <span className="value">{health.postgisVersion || 'N/A'}</span>
              </div>
              <div className="status-row">
                <span className="label">Currency / Timezone</span>
                <span className="value">
                  {health.currency} / {health.timezone}
                </span>
              </div>
            </>
          )}
        </div>

        <div className="actions-row">
          <button type="button" onClick={checkHealth} disabled={loading}>
            {loading ? 'Checking...' : 'Re-check Health'}
          </button>

          {user ? (
            <Link to={`/${user.role}`} className="btn-secondary link-btn">
              Open {user.role} dashboard
            </Link>
          ) : (
            <Link to="/register" className="btn-secondary link-btn">
              Create account
            </Link>
          )}
        </div>
      </section>
    </main>
  );
}
