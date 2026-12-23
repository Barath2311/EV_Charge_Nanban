import { useEffect, useState } from 'react';
import { apiFetch } from '../api/client.js';

export default function RatingPanel({ booking, isDriver }) {
  const [rating, setRating] = useState(null);
  const [loaded, setLoaded] = useState(false);
  const [score, setScore] = useState(5);
  const [comment, setComment] = useState('');
  const [error, setError] = useState('');
  const [submitting, setSubmitting] = useState(false);

  useEffect(() => {
    if (booking.status !== 'completed') {
      return;
    }

    apiFetch(`/api/ratings/booking/${booking.id}`)
      .then((data) => setRating(data))
      .catch(() => setRating(null))
      .finally(() => setLoaded(true));
  }, [booking.id, booking.status]);

  async function handleSubmit(event) {
    event.preventDefault();
    setSubmitting(true);
    setError('');
    try {
      const created = await apiFetch('/api/ratings', {
        method: 'POST',
        body: JSON.stringify({
          bookingId: booking.id,
          score,
          comment: comment || null,
        }),
      });
      setRating(created);
    } catch (err) {
      setError(err.message || 'Could not submit rating.');
    } finally {
      setSubmitting(false);
    }
  }

  if (booking.status !== 'completed' || !loaded) {
    return null;
  }

  if (rating) {
    return (
      <div className="rating-display">
        <strong>
          {isDriver ? 'Your rating:' : 'Driver rating:'} {'★'.repeat(rating.score)}
          {'☆'.repeat(5 - rating.score)} ({rating.score}/5)
        </strong>
        {rating.comment && <p className="listing-notes">&ldquo;{rating.comment}&rdquo;</p>}
      </div>
    );
  }

  if (!isDriver) {
    return null;
  }

  return (
    <form onSubmit={handleSubmit} className="rating-form form">
      {error && <div className="alert-error">{error}</div>}
      <div className="star-row">
        <span className="label">Rate this host:</span>
        {[1, 2, 3, 4, 5].map((value) => (
          <button
            key={value}
            type="button"
            className={`star-btn ${value <= score ? 'star-active' : ''}`}
            onClick={() => setScore(value)}
            aria-label={`Rate ${value} out of 5`}
          >
            ★
          </button>
        ))}
        <span className="value">{score}/5</span>
      </div>

      <textarea
        rows={2}
        maxLength={1000}
        placeholder="Optional feedback about charger access, speed, or host..."
        value={comment}
        onChange={(e) => setComment(e.target.value)}
      />

      <div>
        <button type="submit" className="btn-sm" disabled={submitting}>
          {submitting ? 'Submitting...' : 'Submit Rating'}
        </button>
      </div>
    </form>
  );
}
