// Zustandsautomat einer Kachel (data-model.md › 6.1 TileState, research.md › R7).
// Rein: die Uhr kommt als `now` (ms) herein, Seiteneffekte gehen als `effects` hinaus.

/** Zeit bis „connecting“ ohne ersten Frame zu „nosignal“ wird. */
export const CONNECT_TIMEOUT_MS = 15_000;

/**
 * Neue Kachel im Zustand `idle`.
 * @param {{stallSeconds?: number, retrySeconds?: number}} [settings] PlaybackSettings
 */
export function initialTile({ stallSeconds = 10, retrySeconds = 30 } = {}) {
  return { status: 'idle', since: 0, lastFrameAt: 0, stallSeconds, retrySeconds };
}

const unchanged = (state) => ({ state, effects: [] });

const toNoSignal = (state, now) => ({
  state: { ...state, status: 'nosignal', since: now },
  effects: ['destroyHls', 'scheduleRetry'],
});

const toConnecting = (state, now) => ({
  state: { ...state, status: 'connecting', since: now, lastFrameAt: 0 },
  effects: ['startHls'],
});

/**
 * Wendet ein Ereignis auf den Kachelzustand an.
 * @param {ReturnType<typeof initialTile>} state
 * @param {{type: 'start'|'firstFrame'|'frame'|'fatalError'|'tick'|'stop'|'resume'}} event
 * @param {number} now Zeitstempel in ms
 * @returns {{state: object, effects: ('startHls'|'destroyHls'|'scheduleRetry')[]}}
 */
export function reduce(state, event, now) {
  if (event.type === 'stop') {
    if (state.status === 'idle') return unchanged(state);
    const effects = state.status === 'nosignal' ? [] : ['destroyHls'];
    return { state: { ...state, status: 'idle', since: now, lastFrameAt: 0 }, effects };
  }

  switch (state.status) {
    case 'idle':
      return event.type === 'start' ? toConnecting(state, now) : unchanged(state);

    case 'connecting':
      if (event.type === 'firstFrame' || event.type === 'frame') {
        return { state: { ...state, status: 'live', since: now, lastFrameAt: now }, effects: [] };
      }
      if (event.type === 'fatalError') return toNoSignal(state, now);
      if (event.type === 'tick' && now - state.since >= CONNECT_TIMEOUT_MS) return toNoSignal(state, now);
      return unchanged(state);

    case 'live':
      if (event.type === 'frame' || event.type === 'firstFrame') {
        return { state: { ...state, lastFrameAt: now }, effects: [] };
      }
      if (event.type === 'fatalError') return toNoSignal(state, now);
      if (event.type === 'tick' && now - state.lastFrameAt >= state.stallSeconds * 1000) {
        return toNoSignal(state, now);
      }
      return unchanged(state);

    case 'nosignal':
      if (event.type === 'resume' || event.type === 'start') return toConnecting(state, now);
      if (event.type === 'tick' && now - state.since >= state.retrySeconds * 1000) return toConnecting(state, now);
      return unchanged(state);

    default:
      return unchanged(state);
  }
}
