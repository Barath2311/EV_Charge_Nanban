export const HOST_TYPE_LABELS = {
  hotel: 'Hotel',
  restaurant: 'Restaurant',
  market: 'Market',
  home: 'Home',
};

export const HOST_TYPE_FORM_OPTIONS = [
  { value: 'hotel', label: 'Hotel / Stay' },
  { value: 'restaurant', label: 'Restaurant / Cafe' },
  { value: 'market', label: 'Shopping Market / Mall' },
  { value: 'home', label: 'Home Owner' },
];

export const PLUG_TYPE_LABELS = {
  type2: 'Type 2',
  ccs2: 'CCS2',
  bharat_ac001: 'Bharat AC-001',
  bharat_dc001: 'Bharat DC-001',
  gb_t: 'GB/T',
  wall_15a: '15A Wall',
};

export const PLUG_TYPE_FORM_OPTIONS = [
  { value: 'type2', label: 'Type 2 (AC)' },
  { value: 'ccs2', label: 'CCS2 (DC Fast)' },
  { value: 'bharat_ac001', label: 'Bharat AC-001' },
  { value: 'bharat_dc001', label: 'Bharat DC-001' },
  { value: 'gb_t', label: 'GB/T' },
  { value: 'wall_15a', label: '15A Wall Socket' },
];

export function getHostTypeLabel(value) {
  return HOST_TYPE_LABELS[value] || value || 'Host';
}

export function getPlugTypeLabel(value) {
  return PLUG_TYPE_LABELS[value] || value || 'Unknown plug';
}
