import { Link, useNavigate } from 'react-router-dom';
import { useAuth } from '../context/AuthContext.jsx';

export default function Navbar() {
  const { user, logout } = useAuth();
  const navigate = useNavigate();

  async function handleLogout() {
    await logout();
    navigate('/login');
  }

  return (
    <header className="navbar">
      <div className="navbar-inner">
        <Link to="/" className="brand">
          ChargeNanban
        </Link>

        <nav className="nav-links">
          <Link to="/map">Explore Map</Link>
          <Link to="/range">Range Check</Link>
          <Link to="/">Status</Link>

          {user ? (
            <>
              <Link to={`/${user.role}`}>Dashboard</Link>
              {(user.role === 'driver' || user.role === 'host') && (
                <Link to="/bookings">Bookings</Link>
              )}
              <span className={`role-pill role-${user.role}`}>{user.role}</span>
              <span className="nav-user">{user.fullName}</span>
              <button type="button" className="btn-secondary btn-sm" onClick={handleLogout}>
                Logout
              </button>
            </>
          ) : (
            <>
              <Link to="/login">Login</Link>
              <Link to="/register" className="btn-primary btn-sm nav-cta">
                Register
              </Link>
            </>
          )}
        </nav>
      </div>
    </header>
  );
}
