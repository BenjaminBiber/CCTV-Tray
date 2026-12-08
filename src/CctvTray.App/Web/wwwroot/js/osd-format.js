// Texte des OSD (contracts/ui-contract.md › OSD-Texte, data-model.md › Camera.name).

const pad = (value) => String(value).padStart(2, '0');

/**
 * Kanal und Name oben links, etwa `CAM 01 ZIEGEN`.
 * @param {number} channel Kanal ab 1
 * @param {string} [name] Anzeigename der Kamera
 * @returns {string}
 */
export function channelLabel(channel, name = '') {
  const label = `CAM ${pad(channel)}`;
  const upper = String(name ?? '').trim().toUpperCase();
  return upper ? `${label} ${upper}` : label;
}

/**
 * Datum und Uhrzeit unten links in Ortszeit: `TT.MM.JJJJ HH:MM:SS`.
 * @param {Date} date
 * @returns {string}
 */
export function timestamp(date) {
  return `${pad(date.getDate())}.${pad(date.getMonth() + 1)}.${date.getFullYear()} `
    + `${pad(date.getHours())}:${pad(date.getMinutes())}:${pad(date.getSeconds())}`;
}

/** Text des Overlays je Kachelzustand; `null` = kein Overlay. */
export function overlayText(status) {
  if (status === 'connecting') return 'CONNECTING…';
  if (status === 'nosignal') return 'NO SIGNAL';
  return null;
}
