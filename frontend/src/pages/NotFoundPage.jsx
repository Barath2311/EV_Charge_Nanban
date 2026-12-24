import { Link } from 'react-router-dom';

export default function NotFoundPage() {
  return (
    <main className="page">
      <section className="card" style={{ textAlign: 'center' }}>
        <span className="badge badge-error">404</span>
        <h1>Page not found</h1>
        <p className="subtitle">
          The page you are looking for does not exist or may have been moved.
        </p>
        <div className="hero-actions">
          <Link to="/" className="link-btn">
            Go Home
          </Link>
          <Link to="/map" className="btn-secondary link-btn">
            Find Chargers
          </Link>
        </div>
      </section>
    </main>
  );
}
