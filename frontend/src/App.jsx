import { BrowserRouter, Route, Routes } from 'react-router-dom';
import Navbar from './components/Navbar.jsx';
import ProtectedRoute from './components/ProtectedRoute.jsx';
import { AuthProvider } from './context/AuthContext.jsx';
import AdminVerificationPage from './pages/AdminVerificationPage.jsx';
import BookingsPage from './pages/BookingsPage.jsx';
import HomePage from './pages/HomePage.jsx';
import HostDashboardPage from './pages/HostDashboardPage.jsx';
import LoginPage from './pages/LoginPage.jsx';
import MapSearchPage from './pages/MapSearchPage.jsx';
import NotFoundPage from './pages/NotFoundPage.jsx';
import RangeCheckPage from './pages/RangeCheckPage.jsx';
import RegisterPage from './pages/RegisterPage.jsx';

export default function App() {
  return (
    <BrowserRouter>
      <AuthProvider>
        <Navbar />
        <Routes>
          <Route path="/" element={<HomePage />} />
          <Route path="/map" element={<MapSearchPage />} />
          <Route path="/range" element={<RangeCheckPage />} />
          <Route path="/login" element={<LoginPage />} />
          <Route path="/register" element={<RegisterPage />} />

          <Route
            path="/driver"
            element={
              <ProtectedRoute allowedRoles={['driver']}>
                <MapSearchPage />
              </ProtectedRoute>
            }
          />

          <Route
            path="/host"
            element={
              <ProtectedRoute allowedRoles={['host']}>
                <HostDashboardPage />
              </ProtectedRoute>
            }
          />

          <Route
            path="/admin"
            element={
              <ProtectedRoute allowedRoles={['admin']}>
                <AdminVerificationPage />
              </ProtectedRoute>
            }
          />

          <Route
            path="/bookings"
            element={
              <ProtectedRoute allowedRoles={['driver', 'host']}>
                <BookingsPage />
              </ProtectedRoute>
            }
          />

          <Route path="*" element={<NotFoundPage />} />
        </Routes>
      </AuthProvider>
    </BrowserRouter>
  );
}
