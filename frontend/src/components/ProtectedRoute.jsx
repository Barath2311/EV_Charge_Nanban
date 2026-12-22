import { Navigate } from 'react-router-dom';
import { useAuth } from '../context/AuthContext.jsx';

export default function ProtectedRoute({ allowedRoles, children }) {
  const { user, loading } = useAuth();

  if (loading) {
    return (
      <main className="page">
        <section className="card">
          <p className="label">Checking your session...</p>
        </section>
      </main>
    );
  }

  if (!user) {
    return <Navigate to="/login" replace />;
  }

  if (allowedRoles && !allowedRoles.includes(user.role)) {
    return (
      <main className="page">
        <section className="card">
          <span className="badge badge-error">403 • Access Denied</span>
          <h1>Not authorized</h1>
          <p className="subtitle">
            Your account role is <strong>{user.role}</strong>, which does not have access to this
            section.
          </p>
        </section>
      </main>
    );
  }

  return children;
}
