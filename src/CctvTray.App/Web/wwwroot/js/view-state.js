// Ansichtszustand des Flyouts: Raster oder Einzelansicht (data-model.md › 6.3 ViewState).
// Rein und ohne DOM; main.js setzt die Ergebnisse um.

/**
 * @typedef {{mode: 'grid' | 'single', focusedChannel: number | null, audioOn: boolean, sequencer: boolean}} ViewState
 * @typedef {{type: string, channel?: number, channels?: number[], direction?: 1 | -1, previous?: ViewState}} ViewEvent
 */

/** @returns {ViewState} Startzustand: Raster, stumm, Sequencer aus. */
export function initialView() {
  return { mode: 'grid', focusedChannel: null, audioOn: false, sequencer: false };
}

const GRID = initialView();

function sortedChannels(channels) {
  return [...new Set((channels ?? []).filter((c) => Number.isInteger(c)))].sort((a, b) => a - b);
}

function focus(state, channel, channels) {
  if (!sortedChannels(channels).includes(channel)) return state;
  if (state.mode === 'single' && state.focusedChannel === channel) return { ...state, sequencer: false };
  // Neuer Kanal: Ton gehört zur fokussierten Kamera und beginnt stumm (FR-013), manuelle Wahl stoppt den Sequencer (FR-040).
  return { mode: 'single', focusedChannel: channel, audioOn: false, sequencer: false };
}

/**
 * Wendet ein Ereignis an. Unbekannte oder unpassende Ereignisse liefern denselben Zustand zurück.
 *
 * Ereignisse: `select` (Klick, Kontextmenü, Taste 1–9; `channel`), `enter` (Enter: erster Kanal im Raster),
 * `step` (Pfeiltasten; `direction` ±1, mit Umlauf), `back` (Esc/Doppelklick in der Einzelansicht),
 * `advance` (Sequencer-Schritt zu `channel`, nur bei laufendem Sequencer), `toggleAudio`, `toggleSequencer`, `hidden` (Flyout unsichtbar: Ton aus), `channels` (Kamerawechsel per config),
 * `motion-select` (Umschalten bei Bewegung zu `channel`), `motion-restore` (zurück zu `previous`).
 * `channels` enthält die Kanäle mit Kamera.
 * @param {ViewState} state
 * @param {ViewEvent} event
 * @returns {ViewState}
 */
export function reduceView(state, event) {
  const channels = sortedChannels(event.channels);
  switch (event.type) {
    case 'select':
      return focus(state, event.channel, channels);
    case 'enter':
      return state.mode === 'grid' && channels.length > 0 ? focus(state, channels[0], channels) : state;
    case 'step': {
      if (state.mode !== 'single' || channels.length === 0) return state;
      const index = channels.indexOf(state.focusedChannel);
      const direction = event.direction === -1 ? -1 : 1;
      const next = index === -1
        ? channels[0]
        : channels[(index + direction + channels.length) % channels.length];
      return focus(state, next, channels);
    }
    case 'advance': {
      // Schritt des Sequencers: wie ein Kanalwechsel, aber der Sequencer läuft weiter.
      if (state.mode !== 'single' || !state.sequencer || event.channel === state.focusedChannel) return state;
      if (!channels.includes(event.channel)) return state;
      return { mode: 'single', focusedChannel: event.channel, audioOn: false, sequencer: true };
    }
    case 'back':
      return state.mode === 'single' ? GRID : state;
    case 'toggleAudio':
      return state.mode === 'single' ? { ...state, audioOn: !state.audioOn } : state;
    case 'toggleSequencer':
      return state.mode === 'single' ? { ...state, sequencer: !state.sequencer } : state;
    case 'hidden':
      return state.audioOn ? { ...state, audioOn: false } : state;
    case 'motion-select':
      // Automatisches Umschalten bei Bewegung (specs/003 FR-205); stoppt wie eine manuelle Wahl den Sequencer.
      return focus(state, event.channel, channels);
    case 'motion-restore': {
      // Rückkehr zur gemerkten Ansicht; ist deren Kanal weg, ins Raster.
      const previous = event.previous;
      if (!previous) return state;
      if (previous.mode === 'single' && !channels.includes(previous.focusedChannel)) return GRID;
      return { ...previous, audioOn: false };
    }
    case 'channels':
      return state.mode === 'single' && !channels.includes(state.focusedChannel) ? GRID : state;
    default:
      return state;
  }
}
