import { useEffect, useRef } from 'react';
import L from 'leaflet';
import 'leaflet/dist/leaflet.css';

function createMarkerIcon(label, bg) {
  return L.divIcon({
    className: 'cn-map-pin-wrapper',
    html: `<div class="cn-route-pin" style="background:${bg};">${label}</div>`,
    iconSize: [26, 26],
    iconAnchor: [13, 13],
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

export default function RouteMap({
  origin,
  destination,
  route,
  rankedHosts = [],
  pickMode,
  onPick,
}) {
  const containerRef = useRef(null);
  const mapRef = useRef(null);
  const layerRef = useRef(null);
  const pickModeRef = useRef(pickMode);
  const onPickRef = useRef(onPick);

  useEffect(() => {
    pickModeRef.current = pickMode;
  }, [pickMode]);

  useEffect(() => {
    onPickRef.current = onPick;
  }, [onPick]);

  useEffect(() => {
    if (!containerRef.current || mapRef.current) {
      return;
    }

    const map = L.map(containerRef.current).setView([origin.lat, origin.lon], 8);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom: 19,
      attribution: '&copy; OpenStreetMap contributors',
    }).addTo(map);

    const layer = L.layerGroup().addTo(map);

    map.on('click', (event) => {
      onPickRef.current(pickModeRef.current, {
        lat: Number(event.latlng.lat.toFixed(6)),
        lon: Number(event.latlng.lng.toFixed(6)),
      });
    });

    mapRef.current = map;
    layerRef.current = layer;

    return () => {
      map.remove();
      mapRef.current = null;
      layerRef.current = null;
    };
  }, []);

  useEffect(() => {
    if (!mapRef.current || !layerRef.current) {
      return;
    }

    const layer = layerRef.current;
    layer.clearLayers();

    if (route?.geometry?.length >= 2) {
      const latLngs = route.geometry.map((p) => [p.latitude, p.longitude]);
      const polyline = L.polyline(latLngs, {
        color: route.isFallback ? '#b45309' : '#0b6e4f',
        weight: 4,
        dashArray: route.isFallback ? '8 8' : null,
      }).addTo(layer);

      mapRef.current.fitBounds(polyline.getBounds().pad(0.18));
    } else {
      const bounds = L.latLngBounds([
        [origin.lat, origin.lon],
        [destination.lat, destination.lon],
      ]);
      mapRef.current.fitBounds(bounds.pad(0.25));
    }

    L.marker([origin.lat, origin.lon], { icon: createMarkerIcon('A', '#0b6e4f') })
      .bindPopup('<strong>Origin (A)</strong>')
      .addTo(layer);

    L.marker([destination.lat, destination.lon], { icon: createMarkerIcon('B', '#b91c1c') })
      .bindPopup('<strong>Destination (B)</strong>')
      .addTo(layer);

    for (const host of rankedHosts) {
      L.marker([host.latitude, host.longitude], {
        icon: createMarkerIcon(String(host.rank), '#0369a1'),
      })
        .bindPopup(`
          <strong>#${escapeHtml(host.rank)} ${escapeHtml(host.title)}</strong><br/>
          Score: <strong>${escapeHtml(host.scoreBreakdown?.totalScore)}/100</strong><br/>
          Detour: +${escapeHtml(host.detourKm)} km • ${escapeHtml(host.chargerKw)} kW • ₹${Number(host.pricePerKwh).toFixed(2)}/kWh
          ${host.isApproximateLocation ? '<br/><em style="color:#0b6e4f;">Approx. home-host pin</em>' : ''}
        `)
        .addTo(layer);
    }
  }, [origin, destination, route, rankedHosts]);

  return <div ref={containerRef} className="leaflet-search-map" />;
}
