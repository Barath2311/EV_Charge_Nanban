import { Link } from 'react-router-dom';
import { useAuth } from '../context/AuthContext.jsx';

const STEPS = [
  {
    number: '1',
    title: 'Check',
    description:
      'Enter your battery level, efficiency, and destination to see if you can make the trip with a 10% safety reserve.',
  },
  {
    number: '2',
    title: 'Book',
    description:
      'Pick a verified hotel, restaurant, market, or home charger within your reach and reserve a time slot.',
  },
  {
    number: '3',
    title: 'Charge',
    description:
      'Share your one-time code to start charging, verify the energy units entered, and complete your mock payment.',
  },
];

export default function HomePage() {
  const { user } = useAuth();

  return (
    <main className="landing-page">
      <section className="hero">
        <span className="badge">Community EV Charging</span>
        <h1 className="hero-title">Charge without range anxiety, wherever you drive.</h1>
        <p className="hero-subtitle">
          Discover verified chargers hosted by stay hotels, restaurants, shopping markets, and
          home owners — and book only the stops you can actually reach.
        </p>

        <div className="hero-actions">
          <Link to="/range" className="link-btn">
            Plan a trip
          </Link>
          <Link to="/map" className="btn-secondary link-btn">
            Find chargers
          </Link>
        </div>

        {!user && (
          <p className="hero-note">
            Want to share your charger? <Link to="/register">Register as a host</Link>
          </p>
        )}
      </section>

      <section className="steps-section" aria-label="How ChargeNanban works">
        <h2 className="steps-heading">How it works</h2>
        <div className="steps-grid">
          {STEPS.map((step) => (
            <article key={step.number} className="step-card">
              <span className="step-num">{step.number}</span>
              <h3>{step.title}</h3>
              <p>{step.description}</p>
            </article>
          ))}
        </div>
      </section>
    </main>
  );
}
