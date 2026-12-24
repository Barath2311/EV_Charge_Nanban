export const COIMBATORE_COORDS = { lat: 11.0168, lon: 76.9558 };

/**
 * Attempts to read the browser's current geolocation once.
 * Always resolves (never rejects) with Coimbatore as the fallback center.
 */
export function getUserLocation(timeoutMs = 5000) {
  return new Promise((resolve) => {
    if (!navigator.geolocation) {
      resolve({ ...COIMBATORE_COORDS, fromGeolocation: false });
      return;
    }

    navigator.geolocation.getCurrentPosition(
      (position) => {
        resolve({
          lat: Number(position.coords.latitude.toFixed(6)),
          lon: Number(position.coords.longitude.toFixed(6)),
          fromGeolocation: true,
        });
      },
      () => {
        resolve({ ...COIMBATORE_COORDS, fromGeolocation: false });
      },
      { enableHighAccuracy: false, timeout: timeoutMs, maximumAge: 60_000 }
    );
  });
}

/**
 * Button-triggered place search using public Nominatim.
 * Never call this on keystrokes / autocomplete.
 */
export async function searchPlace(query) {
  const trimmed = query.trim();
  if (trimmed.length < 2) {
    throw new Error('Enter at least 2 characters to search for a place.');
  }

  const url = `https://nominatim.openstreetmap.org/search?format=json&limit=5&countrycodes=in&q=${encodeURIComponent(trimmed)}`;
  const response = await fetch(url, {
    headers: { Accept: 'application/json' },
  });

  if (response.status === 429) {
    throw new Error('Place search is temporarily busy. Wait a moment and try again.');
  }

  if (!response.ok) {
    throw new Error('Could not search places right now. Click on the map instead.');
  }

  const data = await response.json();
  if (!Array.isArray(data) || data.length === 0) {
    throw new Error(`No places found for "${trimmed}". Try a nearby town or click the map.`);
  }

  return data.map((item) => ({
    label: item.display_name,
    lat: Number(Number(item.lat).toFixed(6)),
    lon: Number(Number(item.lon).toFixed(6)),
  }));
}
