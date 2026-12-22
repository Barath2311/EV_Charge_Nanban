import { BrowserRouter, Route, Routes } from 'react-router-dom';
import Navbar from './components/Navbar.jsx';
import ProtectedRoute from './components/ProtectedRoute.jsx';
import { AuthProvider } from './context/AuthContext.jsx';
import HomePage from './pages/HomePage.jsx';
import LoginPage from './pages/LoginPage.jsx';
import RegisterPage from './pages/RegisterPage.jsx';
import RolePlaceholderPage from './pages/RolePlaceholderPage.jsx';

export default function App() {
  return (
    <BrowserRouter>
      <AuthProvider>
        <Navbar />
        <Routes>
          <Route path="/" element={<HomePage />} />
          <Route path="/login" element={<LoginPage />} />
          <Route path="/register" element={<RegisterPage />} />

          <Route
            path="/driver"
            element={
              <ProtectedRoute allowedRoles={['driver']}>
                <RolePlaceholderPage
                  title="Driver Dashboard"
                  description="Only authenticated drivers can view this page."
                  nextPhaseNote="Map search, range check, host ranking, and bookings arrive in Phases 4–7."
                />
              </ProtectedRoute>
            }
          />

          <Route
            path="/host"
            element={
              <ProtectedRoute allowedRoles={['host']}>
                <RolePlaceholderPage
                  title="Host Dashboard"
                  description="Only authenticated hosts can view this page."
                  nextPhaseNote="Charger listing management arrives in Phase 2."
                />
              </ProtectedRoute>
            }
          />

          <Route
            path="/admin"
            element={
              <ProtectedRoute allowedRoles={['admin']}>
                <RolePlaceholderPage
                  title="Admin Dashboard"
                  description="Only the seeded admin account can view this page."
                  nextPhaseNote="Pending host verification arrives in Phase 3."
                />
              </ProtectedRoute>
            }
          />
        </Routes>
      </AuthProvider>
    </BrowserRouter>
  );
}
