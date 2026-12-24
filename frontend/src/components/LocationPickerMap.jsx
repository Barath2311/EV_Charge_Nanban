import { useEffect, useRef } from 'react';
import L from 'leaflet';
import 'leaflet/dist/leaflet.css';
import { COIMBATORE_COORDS } from '../utils/location.js';

const DEFAULT_CENTER = [COIMBATORE_COORDS.lat, COIMBATORE_COORDS.lon]; // Coimbatore

const CHARGER_ICON_SVG =
  '<svg viewBox="0 0 24 24" width="14" height="14" fill="currentColor" aria-hidden="true">' +
  '<path d="M13 2L4 14h6l-1 8 9-12h-6l1-8z"/>' +
  '</svg>';

function createPinIcon() {
  return L.divIcon({
    className: 'cn-map-pin-wrapper',
    html: `<div class="cn-map-pin">${CHARGER_ICON_SVG}</div>`,
    iconSize: [30, 30],
    iconAnchor: [15, 15],
  });
}

export default function LocationPickerMap({ latitude, longitude, onChange }) {
  const containerRef = useRef(null);
  const mapRef = useRef(null);
  const markerRef = useRef(null);
  const onChangeRef = useRef(onChange);

  useEffect(() => {
    onChangeRef.current = onChange;
  }, [onChange]);

  useEffect(() => {
    if (!containerRef.current || mapRef.current) {
      return;
    }

    const hasCoords = Number.isFinite(latitude) && Number.isFinite(longitude);
    const initialCenter = hasCoords ? [latitude, longitude] : DEFAULT_CENTER;

    const map = L.map(containerRef.current).setView(initialCenter, hasCoords ? 14 : 11);

    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom: 19,
      attribution: '&copy; OpenStreetMap contributors',
    }).addTo(map);

    const marker = L.marker(initialCenter, {
      draggable: true,
      icon: createPinIcon(),
    }).addTo(map);

    marker.on('dragend', () => {
      const pos = marker.getLatLng();
      onChangeRef.current(Number(pos.lat.toFixed(6)), Number(pos.lng.toFixed(6)));
    });

    map.on('click', (event) => {
      const { lat, lng } = event.latlng;
      marker.setLatLng([lat, lng]);
      onChangeRef.current(Number(lat.toFixed(6)), Number(lng.toFixed(6)));
    });

    mapRef.current = map;
    markerRef.current = marker;

    return () => {
      map.remove();
      mapRef.current = null;
      markerRef.current = null;
    };
  }, []);

  useEffect(() => {
    if (!mapRef.current || !markerRef.current) {
      return;
    }

    if (!Number.isFinite(latitude) || !Number.isFinite(longitude)) {
      return;
    }

    const current = markerRef.current.getLatLng();
    if (
      Math.abs(current.lat - latitude) > 0.00001 ||
      Math.abs(current.lng - longitude) > 0.00001
    ) {
      markerRef.current.setLatLng([latitude, longitude]);
      mapRef.current.setView([latitude, longitude]);
    }
  }, [latitude, longitude]);

  return <div ref={containerRef} className="leaflet-picker" />;
}
