import { useEffect, useRef } from 'react';
import L from 'leaflet';
import 'leaflet/dist/leaflet.css';
import { getPlugTypeLabel } from '../utils/labels.js';
import { getCssVar } from '../utils/theme.js';

const CHARGER_ICON_SVG =
  '<svg viewBox="0 0 24 24" width="12" height="12" fill="currentColor" aria-hidden="true">' +
  '<path d="M13 2L4 14h6l-1 8 9-12h-6l1-8z"/>' +
  '</svg>';

const HOST_PIN_CLASSES = {
  hotel: 'cn-host-pin-hotel',
  restaurant: 'cn-host-pin-restaurant',
  market: 'cn-host-pin-market',
  home: 'cn-host-pin-home',
};

function createMarkerIcon(label, variantClass) {
  return L.divIcon({
    className: 'cn-map-pin-wrapper',
    html: `<div class="cn-route-pin ${variantClass}">${label}</div>`,
    iconSize: [28, 28],
    iconAnchor: [14, 14],
    popupAnchor: [0, -14],
  });
}

function createRankedHostIcon(rank, hostType, isApproximate, isSelected) {
  const typeClass = HOST_PIN_CLASSES[hostType] || 'cn-route-pin-ranked';
  const approxClass = isApproximate ? ' cn-host-pin-approx' : '';
  const selectedClass = isSelected ? ' cn-host-pin-selected' : '';

  return L.divIcon({
    className: 'cn-map-pin-wrapper',
    html: `<div class="cn-host-badge ${typeClass}${approxClass}${selectedClass}">${CHARGER_ICON_SVG}<span>#${rank}</span></div>`,
    iconSize: [44, 24],
    iconAnchor: [22, 12],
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

const EMPTY_HOSTS = [];

export default function RouteMap({
  origin,
  destination,
  route,
  rankedHosts = EMPTY_HOSTS,
  selectedHostId = null,
  onSelectHost,
  pickMode,
  onPick,
}) {
  const containerRef = useRef(null);
  const mapRef = useRef(null);
  const routeLayerRef = useRef(null);
  const markerLayerRef = useRef(null);
  const pickModeRef = useRef(pickMode);
  const onPickRef = useRef(onPick);
  const onSelectHostRef = useRef(onSelectHost);

  useEffect(() => {
    pickModeRef.current = pickMode;
  }, [pickMode]);

  useEffect(() => {
    onPickRef.current = onPick;
  }, [onPick]);

  useEffect(() => {
    onSelectHostRef.current = onSelectHost;
  }, [onSelectHost]);

  useEffect(() => {
    if (!containerRef.current || mapRef.current) {
      return;
    }

    const map = L.map(containerRef.current).setView([origin.lat, origin.lon], 8);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom: 19,
      attribution: '&copy; OpenStreetMap contributors',
    }).addTo(map);

    const routeLayer = L.layerGroup().addTo(map);
    const markerLayer = L.layerGroup().addTo(map);

    map.on('click', (event) => {
      onPickRef.current(pickModeRef.current, {
        lat: Number(event.latlng.lat.toFixed(6)),
        lon: Number(event.latlng.lng.toFixed(6)),
      });
    });

    mapRef.current = map;
    routeLayerRef.current = routeLayer;
    markerLayerRef.current = markerLayer;

    return () => {
      map.remove();
      mapRef.current = null;
      routeLayerRef.current = null;
      markerLayerRef.current = null;
    };
  }, []);

  // Draw route & fit map bounds ONLY when origin, destination, or route changes.
  useEffect(() => {
    if (!mapRef.current || !routeLayerRef.current) {
      return;
    }

    const routeOsrmColor = getCssVar('--map-route-osrm');
    const routeFallbackColor = getCssVar('--map-route-fallback');
    const outlineColor = getCssVar('--map-pin-border');
    const routeLayer = routeLayerRef.current;
    routeLayer.clearLayers();

    if (route?.geometry?.length >= 2) {
      const latLngs = route.geometry.map((p) => [p.latitude, p.longitude]);

      // Subtle dark casing makes the thicker accent route pop cleanly on dark tiles.
      L.polyline(latLngs, {
        color: outlineColor,
        weight: 10,
        opacity: 0.72,
        lineJoin: 'round',
        lineCap: 'round',
      }).addTo(routeLayer);

      const polyline = L.polyline(latLngs, {
        color: route.isFallback ? routeFallbackColor : routeOsrmColor,
        weight: 6,
        opacity: 0.96,
        lineJoin: 'round',
        lineCap: 'round',
        dashArray: route.isFallback ? '10 10' : null,
      }).addTo(routeLayer);

      mapRef.current.fitBounds(polyline.getBounds(), {
        padding: [48, 48],
        maxZoom: 15,
      });
    } else {
      const bounds = L.latLngBounds([
        [origin.lat, origin.lon],
        [destination.lat, destination.lon],
      ]);
      mapRef.current.fitBounds(bounds, {
        padding: [48, 48],
        maxZoom: 14,
      });
    }
  }, [origin.lat, origin.lon, destination.lat, destination.lon, route]);

  // Redraw A/B and ranked host markers without re-fitting bounds when selection changes.
  useEffect(() => {
    if (!mapRef.current || !markerLayerRef.current) {
      return;
    }

    const markerLayer = markerLayerRef.current;
    markerLayer.clearLayers();

    L.marker([origin.lat, origin.lon], {
      icon: createMarkerIcon('A', 'cn-route-pin-origin'),
      zIndexOffset: 200,
    })
      .bindPopup('<strong>Origin (A)</strong>')
      .addTo(markerLayer);

    L.marker([destination.lat, destination.lon], {
      icon: createMarkerIcon('B', 'cn-route-pin-dest'),
      zIndexOffset: 200,
    })
      .bindPopup('<strong>Destination (B)</strong>')
      .addTo(markerLayer);

    for (const host of rankedHosts) {
      const isSelected = Boolean(selectedHostId && selectedHostId === host.hostId);

      const marker = L.marker([host.latitude, host.longitude], {
        icon: createRankedHostIcon(host.rank, host.hostType, host.isApproximateLocation, isSelected),
        zIndexOffset: isSelected ? 600 : 300,
      })
        .bindPopup(`
          <div class="cn-popup-body">
            <strong>#${escapeHtml(host.rank)} ${escapeHtml(host.title)}</strong><br/>
            Score: <strong>${escapeHtml(host.scoreBreakdown?.totalScore)}/100</strong><br/>
            Detour: +${escapeHtml(host.detourKm)} km • ${escapeHtml(host.chargerKw)} kW • ${escapeHtml(getPlugTypeLabel(host.plugType))} • ₹${Number(host.pricePerKwh).toFixed(2)}/kWh
            ${host.isApproximateLocation ? '<br/><span class="cn-popup-privacy">Approx. home-host pin</span>' : ''}
          </div>
        `);

      marker.on('click', () => {
        onSelectHostRef.current?.(host.hostId);
      });

      marker.addTo(markerLayer);

      if (isSelected) {
        marker.openPopup();
      }
    }
  }, [origin.lat, origin.lon, destination.lat, destination.lon, rankedHosts, selectedHostId]);

  return <div ref={containerRef} className="leaflet-search-map" />;
}
