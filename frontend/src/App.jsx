import { useEffect, useState } from 'react';
import { apiFetch } from './api/client.js';

export default function App() {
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
        <span className="badge">Phase 0 • Setup &amp; Health Check</span>
        <h1>ChargeNanban</h1>
        <p className="subtitle">
          Community EV charger-sharing platform. Verifying API and PostGIS connectivity.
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

        <button type="button" onClick={checkHealth} disabled={loading}>
          {loading ? 'Checking...' : 'Re-check Health'}
        </button>
      </section>
    </main>
  );
}
