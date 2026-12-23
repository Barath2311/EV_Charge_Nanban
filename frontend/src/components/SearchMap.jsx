import { useEffect, useRef } from 'react';
import L from 'leaflet';
import 'leaflet/dist/leaflet.css';

const HOST_COLORS = {
  hotel: '#0369a1',
  restaurant: '#c2410c',
  market: '#7e22ce',
  home: '#0b6e4f',
};

function createCenterIcon() {
  return L.divIcon({
    className: 'cn-map-pin-wrapper',
    html: '<div class="cn-center-pin"></div>',
    iconSize: [18, 18],
    iconAnchor: [9, 9],
  });
}

function createHostIcon(hostType, isApproximate) {
  const color = HOST_COLORS[hostType] || '#0b6e4f';
  const dashed = isApproximate ? 'border-style: dashed;' : '';
  return L.divIcon({
    className: 'cn-map-pin-wrapper',
    html: `<div class="cn-host-pin" style="background:${color};${dashed}"></div>`,
    iconSize: [20, 20],
    iconAnchor: [10, 10],
  });
}

function escapeHtml(value) {
  return String(value ?? '')
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&#39;');
}

export default function SearchMap({ center, radiusKm, hosts, onCenterChange, selectedHostId }) {
  const containerRef = useRef(null);
  const mapRef = useRef(null);
  const overlaysRef = useRef(null);
  const onCenterChangeRef = useRef(onCenterChange);

  useEffect(() => {
    onCenterChangeRef.current = onCenterChange;
  }, [onCenterChange]);

  useEffect(() => {
    if (!containerRef.current || mapRef.current) {
      return;
    }

    const map = L.map(containerRef.current).setView([center.lat, center.lon], 12);

    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom: 19,
      attribution: '&copy; OpenStreetMap contributors',
    }).addTo(map);

    const overlays = L.layerGroup().addTo(map);

    map.on('click', (event) => {
      onCenterChangeRef.current({
        lat: Number(event.latlng.lat.toFixed(6)),
        lon: Number(event.latlng.lng.toFixed(6)),
      });
    });

    mapRef.current = map;
    overlaysRef.current = overlays;

    return () => {
      map.remove();
      mapRef.current = null;
      overlaysRef.current = null;
    };
  }, []);

  useEffect(() => {
    if (!mapRef.current || !overlaysRef.current) {
      return;
    }

    const overlays = overlaysRef.current;
    overlays.clearLayers();

    // Draw search center and radius circle.
    L.circle([center.lat, center.lon], {
      radius: radiusKm * 1000,
      color: '#0b6e4f',
      fillColor: '#0b6e4f',
      fillOpacity: 0.06,
      weight: 1.5,
    }).addTo(overlays);

    L.marker([center.lat, center.lon], { icon: createCenterIcon() })
      .bindPopup('<strong>Search center</strong><br/>Click anywhere on the map to move.')
      .addTo(overlays);

    // Draw verified host markers.
    for (const host of hosts) {
      const marker = L.marker([host.latitude, host.longitude], {
        icon: createHostIcon(host.hostType, host.isApproximateLocation),
      });

      const privacyNote = host.isApproximateLocation
        ? '<br/><em style="color:#0b6e4f;">Approximate pin (home host privacy)</em>'
        : '';

      const distanceText = host.distanceKm != null ? `${host.distanceKm} km away` : '';

      marker.bindPopup(`
        <div style="min-width:190px;">
          <strong>${escapeHtml(host.title)}</strong><br/>
          <span style="text-transform:capitalize;">${escapeHtml(host.hostType)}</span> • ${escapeHtml(host.chargerKw)} kW • ${escapeHtml(host.plugType)}<br/>
          <strong>₹${Number(host.pricePerKwh).toFixed(2)}/kWh</strong> • ${host.isOpenNow ? 'Open now' : 'Closed now'}<br/>
          ${distanceText ? `<span>${escapeHtml(distanceText)}</span><br/>` : ''}
          <span>${escapeHtml(host.displayAddress)}</span>
          ${privacyNote}
        </div>
      `);

      marker.addTo(overlays);

      if (host.isApproximateLocation) {
        L.circle([host.latitude, host.longitude], {
          radius: 260,
          color: '#0b6e4f',
          dashArray: '4 4',
          weight: 1,
          fillOpacity: 0.08,
        }).addTo(overlays);
      }

      if (selectedHostId && selectedHostId === host.id) {
        marker.openPopup();
        mapRef.current.panTo([host.latitude, host.longitude]);
      }
    }
  }, [center, radiusKm, hosts, selectedHostId]);

  useEffect(() => {
    if (mapRef.current) {
      mapRef.current.setView([center.lat, center.lon]);
    }
  }, [center.lat, center.lon]);

  return <div ref={containerRef} className="leaflet-search-map" />;
}
