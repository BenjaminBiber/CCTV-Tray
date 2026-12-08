// Sequencer der Einzelansicht (FR-040): schaltet reihum durch die erreichbaren Kameras.
// Reiner Kern (`nextChannel`, `intervalMs`) und eine dünne Timer-Hülle; der Ansichtszustand liegt in view-state.js.

const DEFAULT_SECONDS = 10;
const MIN_SECONDS = 3;
const MAX_SECONDS = 120;

/**
 * Nächster Kanal nach `current` mit Umlauf, der nicht `nosignal` ist.
 * @param {number[]} channels Kanäle mit Kamera
 * @param {Map<number, string>} states Kachelzustand je Kanal; fehlender Eintrag gilt als erreichbar
 * @param {number | null} current aktuell gezeigter Kanal
 * @returns {number | null} `null`, wenn kein anderer Kanal erreichbar ist (die Ansicht bleibt stehen)
 */
export function nextChannel(channels, states, current) {
  const sorted = [...new Set(channels)].sort((a, b) => a - b);
  const start = sorted.indexOf(current);
  for (let step = 1; step <= sorted.length; step += 1) {
    const channel = sorted[(start + step + sorted.length) % sorted.length];
    if (channel !== current && states.get(channel) !== 'nosignal') return channel;
  }
  return null;
}

/**
 * Intervall in ms aus `playback.sequencerSeconds`, begrenzt auf 3–120 s (data-model.md › PlaybackSettings).
 * @param {number | undefined} seconds
 */
export function intervalMs(seconds) {
  const value = Number.isFinite(seconds) ? seconds : DEFAULT_SECONDS;
  return Math.min(MAX_SECONDS, Math.max(MIN_SECONDS, value)) * 1000;
}

/**
 * Timer-Hülle um `nextChannel`.
 * @param {{
 *   intervalSeconds: () => number | undefined,
 *   getChannels: () => number[],
 *   getStates: () => Map<number, string>,
 *   getCurrent: () => number | null,
 *   onAdvance: (channel: number) => void,
 *   paused?: () => boolean,
 *   timers?: {setInterval: typeof setInterval, clearInterval: typeof clearInterval},
 * }} deps
 */
export function createSequencer(deps) {
  const timers = deps.timers ?? { setInterval: (...args) => setInterval(...args), clearInterval: (id) => clearInterval(id) };
  let handle = null;

  function onTick() {
    if (deps.paused?.()) return;
    const channel = nextChannel(deps.getChannels(), deps.getStates(), deps.getCurrent());
    if (channel !== null) deps.onAdvance(channel);
  }

  function stop() {
    if (handle === null) return;
    timers.clearInterval(handle);
    handle = null;
  }

  function start() {
    if (handle !== null) return;
    handle = timers.setInterval(onTick, intervalMs(deps.intervalSeconds()));
  }

  return {
    /** Startet den Timer; bei laufendem Timer ohne Wirkung. */
    start,
    /** Stoppt den Timer. */
    stop,
    /** Startet den Timer neu, z. B. mit geändertem Intervall. */
    restart() { stop(); start(); },
    /** Ob der Timer läuft. */
    get running() { return handle !== null; },
  };
}
