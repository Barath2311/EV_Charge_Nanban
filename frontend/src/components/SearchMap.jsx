import { useEffect, useRef } from 'react';
import L from 'leaflet';
import { getHostTypeLabel, getPlugTypeLabel } from '../utils/labels.js';
import { getCssVar } from '../utils/theme.js';

const HOST_PIN_CLASSES = {
  hotel: 'cn-host-pin-hotel',
  restaurant: 'cn-host-pin-restaurant',
  market: 'cn-host-pin-market',
  home: 'cn-host-pin-home',
};

const CHARGER_ICON_SVG =
  '<svg viewBox="0 0 24 24" width="12" height="12" fill="currentColor" aria-hidden="true">' +
  '<path d="M13 2L4 14h6l-1 8 9-12h-6l1-8z"/>' +
  '</svg>';

function createCenterIcon() {
  return L.divIcon({
    className: 'cn-map-pin-wrapper',
    html: '<div class="cn-center-pin"></div>',
    iconSize: [18, 18],
    iconAnchor: [9, 9],
  });
}

function createHostIcon(hostType, pricePerKwh, isApproximate, isSelected) {
  const typeClass = HOST_PIN_CLASSES[hostType] || 'cn-host-pin-home';
  const approxClass = isApproximate ? ' cn-host-pin-approx' : '';
  const selectedClass = isSelected ? ' cn-host-pin-selected' : '';
  const priceText = `₹${Math.round(Number(pricePerKwh) || 0)}`;

  return L.divIcon({
    className: 'cn-map-pin-wrapper',
    html: `<div class="cn-host-badge ${typeClass}${approxClass}${selectedClass}">${CHARGER_ICON_SVG}<span>${priceText}</span></div>`,
    iconSize: [54, 24],
    iconAnchor: [27, 12],
    popupAnchor: [0, -14],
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

export default function SearchMap({
  center,
  radiusKm,
  hosts,
  onCenterChange,
  selectedHostId,
  onSelectHost,
}) {
  const containerRef = useRef(null);
  const mapRef = useRef(null);
  const overlaysRef = useRef(null);
  const prevRadiusRef = useRef(radiusKm);
  const onCenterChangeRef = useRef(onCenterChange);
  const onSelectHostRef = useRef(onSelectHost);

  useEffect(() => {
    onCenterChangeRef.current = onCenterChange;
  }, [onCenterChange]);

  useEffect(() => {
    onSelectHostRef.current = onSelectHost;
  }, [onSelectHost]);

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

    const accentColor = getCssVar('--accent');
    const homeColor = getCssVar('--host-home');
    const overlays = overlaysRef.current;
    overlays.clearLayers();

    // Draw search center and radius circle.
    const radiusCircle = L.circle([center.lat, center.lon], {
      radius: radiusKm * 1000,
      color: accentColor,
      fillColor: accentColor,
      fillOpacity: 0.08,
      weight: 1.5,
    }).addTo(overlays);

    if (prevRadiusRef.current !== radiusKm) {
      prevRadiusRef.current = radiusKm;
      mapRef.current.fitBounds(radiusCircle.getBounds(), { padding: [24, 24] });
    }

    L.marker([center.lat, center.lon], { icon: createCenterIcon() })
      .bindPopup('<strong>Search center</strong><br/>Click anywhere on the map to move.')
      .addTo(overlays);

    // Draw verified host markers with charger icon and price pill.
    for (const host of hosts) {
      const isSelected = Boolean(selectedHostId && selectedHostId === host.id);

      const marker = L.marker([host.latitude, host.longitude], {
        icon: createHostIcon(host.hostType, host.pricePerKwh, host.isApproximateLocation, isSelected),
        zIndexOffset: isSelected ? 600 : 100,
      });

      const privacyNote = host.isApproximateLocation
        ? '<br/><span class="cn-popup-privacy">Approximate pin (home host privacy)</span>'
        : '';

      const distanceText = host.distanceKm != null ? `${host.distanceKm} km away` : '';

      marker.bindPopup(`
        <div class="cn-popup-body">
          <strong>${escapeHtml(host.title)}</strong><br/>
          <span>${escapeHtml(getHostTypeLabel(host.hostType))}</span> • ${escapeHtml(host.chargerKw)} kW • ${escapeHtml(getPlugTypeLabel(host.plugType))}<br/>
          <strong>₹${Number(host.pricePerKwh).toFixed(2)}/kWh</strong> • ${host.isOpenNow ? 'Open now' : 'Closed now'}<br/>
          ${distanceText ? `<span>${escapeHtml(distanceText)}</span><br/>` : ''}
          <span>${escapeHtml(host.displayAddress)}</span>
          ${privacyNote}
        </div>
      `);

      marker.on('click', () => {
        onSelectHostRef.current?.(host.id);
      });

      marker.addTo(overlays);

      if (host.isApproximateLocation) {
        L.circle([host.latitude, host.longitude], {
          radius: 260,
          color: homeColor,
          dashArray: '4 4',
          weight: 1.5,
          fillOpacity: 0.1,
        }).addTo(overlays);
      }

      if (isSelected) {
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
