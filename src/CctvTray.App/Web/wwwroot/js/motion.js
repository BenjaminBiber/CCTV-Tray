// Bewegung an der Kachel und automatisches Umschalten (specs/003 FR-204, FR-205; contracts/webview-bridge.md › motion.*).
// Ohne Abhängigkeit vom DOM-Global; main.js reicht Elemente und Zeitquelle herein.

/** Mindestabstand zwischen zwei `user.interaction`-Nachrichten. */
export const INTERACTION_THROTTLE_MS = 1000;

/**
 * Setzt oder entfernt die Markierung `motion` (roter Rahmen, blinkendes OSD `MOTION`).
 * @param {{ classList: { toggle(name: string, force: boolean): unknown } } | undefined} element Kachel
 * @param {boolean} active
 */
export function setTileMotion(element, active) {
  element?.classList.toggle('motion', active === true);
}

/**
 * Drosselt Meldungen auf höchstens eine pro Intervall.
 * @param {(kind: string) => void} report
 * @param {() => number} now Millisekunden
 * @param {number} [intervalMs]
 * @returns {(kind: string) => boolean} `true`, wenn gemeldet wurde
 */
export function createThrottledReporter(report, now, intervalMs = INTERACTION_THROTTLE_MS) {
  let last = -Infinity;
  return (kind) => {
    const t = now();
    if (t - last < intervalMs) return false;
    last = t;
    report(kind);
    return true;
  };
}

/**
 * Merkt sich die Ansicht vor dem ersten automatischen Umschalten und liefert die Ereignisse für view-state.js.
 * @returns {{ select(view: object, channel: number): object, restore(): object | null, clear(): void }}
 */
export function createMotionView() {
  /** @type {object | null} */
  let previous = null;
  return {
    select(view, channel) {
      if (previous === null) previous = view;
      return { type: 'motion-select', channel };
    },
    restore() {
      if (previous === null) return null;
      const event = { type: 'motion-restore', previous };
      previous = null;
      return event;
    },
    /** Der Nutzer hat selbst umgeschaltet: nichts mehr zurücknehmen. */
    clear() {
      previous = null;
    },
  };
}

/**
 * Sucht den Kanal einer Kamera.
 * @param {Iterable<[number, { camera: { id: string } }]>} tiles
 * @param {string} cameraId
 * @returns {number | null}
 */
export function channelOfCamera(tiles, cameraId) {
  for (const [channel, tile] of tiles) {
    if (tile.camera?.id === cameraId) return channel;
  }
  return null;
}
