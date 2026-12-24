export default function LoadingSkeleton({ count = 3 }) {
  return (
    <div className="skeleton-stack" aria-busy="true" aria-label="Loading">
      {Array.from({ length: count }).map((_, index) => (
        <div key={index} className="skeleton-card">
          <div className="skeleton-row">
            <div className="skeleton-line skeleton-title" />
            <div className="skeleton-pill" />
          </div>
          <div className="skeleton-line skeleton-medium" />
          <div className="skeleton-line skeleton-short" />
        </div>
      ))}
    </div>
  );
}
