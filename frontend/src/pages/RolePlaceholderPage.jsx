import { useAuth } from '../context/AuthContext.jsx';

export default function RolePlaceholderPage({ title, description, nextPhaseNote }) {
  const { user } = useAuth();

  return (
    <main className="page">
      <section className="card">
        <span className="badge">Protected Route • {user?.role}</span>
        <h1>{title}</h1>
        <p className="subtitle">{description}</p>

        <div className="status-box">
          <div className="status-row">
            <span className="label">Signed in as</span>
            <span className="value">{user?.fullName}</span>
          </div>
          <div className="status-row">
            <span className="label">Email</span>
            <span className="value">{user?.email}</span>
          </div>
          <div className="status-row">
            <span className="label">Role</span>
            <span className="value">{user?.role}</span>
          </div>
        </div>

        <p className="form-footer">{nextPhaseNote}</p>
      </section>
    </main>
  );
}
