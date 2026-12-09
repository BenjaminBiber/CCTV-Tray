// Seitensteuerung von monitor.html (contracts/webview-bridge.md): Raster, Kacheln, Darstellung.

import { send, on } from './bridge.js';
import { layoutFor } from './grid-layout.js';
import { diffCameras } from './camera-diff.js';
import { applyAppearance } from './appearance.js';
import { sharedNoise } from './noise.js';
import { createTile } from './tile.js';
import { initialView, reduceView } from './view-state.js';
import { setTileMotion, createThrottledReporter, createMotionView, channelOfCamera } from './motion.js';
import { createContextMenu, menuItems } from './context-menu.js';
import { createSequencer } from './sequencer.js';
import { canSnapshot, captureFrame, snapshotMessage, MESSAGE_MS } from './snapshot.js';

const Hls = globalThis.Hls;
const noise = sharedNoise();
const screen = document.getElementById('screen');
const grid = document.getElementById('grid');
const empty = document.getElementById('empty');
const bezel = document.getElementById('bezel');
const audioButton = document.getElementById('audio');
const audioIcon = audioButton.querySelector('.material-icons');
const seqButton = document.getElementById('seq');
const snapshotButton = document.getElementById('snapshot');

const BEZEL_IDLE_MS = 3000;
const DOUBLE_CLICK_GUARD_MS = 500;

let view = initialView();
const motionView = createMotionView();
/** Kameras mit laufender Bewegung (IDs), überdauert einen Neuaufbau des Rasters. */
const motionCameras = new Set();
let viewEnteredAt = 0;
let bezelTimer = null;

/** @type {Map<number, ReturnType<typeof createTile>>} Kacheln nach Kanal */
let tiles = new Map();
let playback = {};
let cameraCount = 0;
let running = false;
let visible = true;
let clockTimer = null;

function reportError(message, stack) {
  send('log', { level: 'error', message: String(message), stack: stack ? String(stack) : undefined });
}

window.addEventListener('error', (event) => {
  reportError(`${event.message} (${event.filename}:${event.lineno}:${event.colno})`, event.error?.stack);
});
window.addEventListener('unhandledrejection', (event) => {
  const reason = event.reason;
  reportError(`Unbehandelte Promise-Ablehnung: ${reason?.message ?? reason}`, reason?.stack);
});

function noCameraCell() {
  const cell = document.createElement('div');
  cell.className = 'cell-empty';
  const text = document.createElement('span');
  text.textContent = 'NO CAMERA';
  cell.append(text);
  return cell;
}

function renderGrid() {
  const { cols, rows, cells } = layoutFor(cameraCount);
  document.body.classList.toggle('no-cameras', cells.length === 0);
  empty.hidden = cells.length > 0;
  grid.hidden = cells.length === 0;
  grid.style.gridTemplateColumns = `repeat(${cols}, 1fr)`;
  grid.style.gridTemplateRows = `repeat(${rows}, 1fr)`;
  // Vorhandene Kachel-Elemente werden in derselben Aufgabe verschoben, ihre Videos laufen weiter.
  grid.replaceChildren(...cells.map((channel) => tiles.get(channel)?.element ?? noCameraCell()));
  renderView();
}

/** Kanäle mit Kamera im Raster (1–9). */
function channels() {
  return [...tiles.keys()];
}

// Der Sequencer schaltet nur, solange das Flyout sichtbar ist; die Schritte laufen als `advance` durch den Reducer.
const sequencer = createSequencer({
  intervalSeconds: () => playback.sequencerSeconds,
  getChannels: channels,
  getStates: () => new Map([...tiles].map(([channel, tile]) => [channel, tile.state])),
  getCurrent: () => view.focusedChannel,
  paused: () => !visible,
  onAdvance: (channel) => viewEvent({ type: 'advance', channel }),
});

function renderView() {
  const single = view.mode === 'single';
  grid.classList.toggle('single', single);
  document.body.classList.toggle('view-single', single);
  for (const [channel, tile] of tiles) {
    const focused = single && channel === view.focusedChannel;
    tile.element.classList.toggle('focused', focused);
    tile.setAudio(focused && view.audioOn);
    tile.setSequencer(focused && view.sequencer);
  }
  audioButton.setAttribute('aria-pressed', String(view.audioOn));
  audioIcon.textContent = view.audioOn ? 'volume_up' : 'volume_off';
  seqButton.setAttribute('aria-pressed', String(view.sequencer));
  updateSnapshotButton();
  if (view.sequencer) sequencer.start();
  else sequencer.stop();
}

/** Snapshot-Knopf nur in der Einzelansicht einer Kachel im Zustand `live`. */
function updateSnapshotButton() {
  const focused = view.mode === 'single' ? tiles.get(view.focusedChannel) : undefined;
  snapshotButton.disabled = !canSnapshot(focused?.state);
}

/** Kacheln melden Zustandswechsel über `send`; der Snapshot-Knopf folgt ihnen. */
function sendFromTile(type, payload) {
  send(type, payload);
  if (type === 'tile.state') updateSnapshotButton();
}

/**
 * Nimmt das aktuelle Rohbild einer Kachel auf und schickt es an den Host (research.md › R11).
 * @param {number | null} channel
 */
async function takeSnapshot(channel) {
  const tile = channel === null ? undefined : tiles.get(channel);
  if (!tile || !canSnapshot(tile.state)) return;
  const camera = tile.camera;
  try {
    const frame = await captureFrame(tile.video);
    send('snapshot', { channel: camera.channel, cameraId: camera.id, ...frame });
  } catch (error) {
    send('log', { level: 'warn', message: `monitor: snapshot channel=${camera.channel} failed: ${error?.message ?? error}` });
    tile.notify(snapshotMessage('snapshot.failed'), MESSAGE_MS);
  }
}

function onSnapshotReply(type, message) {
  const tile = tiles.get(message.channel);
  tile?.notify(snapshotMessage(type), MESSAGE_MS, type === 'snapshot.saved');
}

/**
 * Wendet ein Ansichtsereignis an (view-state.js) und setzt das Ergebnis im DOM um.
 * @param {{type: string, channel?: number, direction?: 1 | -1}} event
 * @param {boolean} [automatic] vom Host wegen Bewegung ausgelöst; sonst verwirft eine Nutzeraktion die gemerkte Ansicht
 */
function viewEvent(event, automatic = false) {
  if (!automatic) motionView.clear();
  const previous = view;
  view = reduceView(view, { ...event, channels: channels() });
  if (view === previous) return;
  const switched = view.mode !== previous.mode || view.focusedChannel !== previous.focusedChannel;
  if (switched) {
    viewEnteredAt = performance.now();
    const channel = view.mode === 'single' ? ` channel=${view.focusedChannel}` : '';
    send('log', { level: 'info', message: `monitor: view ${view.mode}${channel}${view.sequencer ? ' (sequencer)' : ''}` });
  }
  if (view.sequencer !== previous.sequencer) {
    send('log', { level: 'info', message: `monitor: sequencer ${view.sequencer ? 'on' : 'off'}` });
  }
  if (view.audioOn !== previous.audioOn) {
    send('log', { level: 'info', message: `monitor: audio ${view.audioOn ? 'on' : 'off'}` });
  }
  renderView();
}

function tick() {
  const date = new Date();
  for (const tile of tiles.values()) tile.tick(date);
}

function updateClock() {
  if (visible && clockTimer === null) {
    for (const tile of tiles.values()) tile.resumeWatchdog();
    tick();
    clockTimer = setInterval(tick, 1000);
  } else if (!visible && clockTimer !== null) {
    clearInterval(clockTimer);
    clockTimer = null;
  }
}

function applyConfig(message) {
  const all = Array.isArray(message.cameras) ? message.cameras : [];
  cameraCount = all.length;
  // Ins Raster kommen nur die Kanäle 1–9 (data-model.md › Camera, Edge Case „mehr als 9“).
  const cameras = all.filter((camera) => Number.isInteger(camera?.channel) && camera.channel >= 1 && camera.channel <= 9);
  playback = message.playback ?? {};
  applyAppearance(document.body, message.appearance);

  const previous = [...tiles.values()].map((tile) => tile.camera);
  const byId = new Map([...tiles.values()].map((tile) => [tile.camera.id, tile]));
  const { keep, add, remove } = diffCameras(previous, cameras);

  for (const camera of remove) byId.get(camera.id)?.dispose();
  const next = new Map();
  for (const { previous: old, next: camera } of keep) {
    const tile = byId.get(old.id);
    tile.update(camera, playback);
    next.set(camera.channel, tile);
  }
  for (const camera of add) {
    const tile = createTile(camera, { Hls, send: sendFromTile, noise, playback });
    next.set(camera.channel, tile);
    if (running) tile.start();
  }
  tiles = next;
  for (const tile of tiles.values()) setTileMotion(tile.element, motionCameras.has(tile.camera.id));
  view = reduceView(view, { type: 'channels', channels: channels() });
  renderGrid();
  // Ein geändertes Intervall gilt ab sofort.
  if (sequencer.running) sequencer.restart();
  send('log', {
    level: 'info',
    message: `monitor: config ${cameras.length} Kameras (neu ${add.length}, behalten ${keep.length}, entfernt ${remove.length}), `
      + `Darstellung ${[...document.body.classList].filter((name) => name.startsWith('fx-') || name.startsWith('look-')).join(' ')}`,
  });
}

on('config', applyConfig);

on('motion.state', (message) => {
  if (typeof message.cameraId !== 'string') return;
  if (message.active === true) motionCameras.add(message.cameraId);
  else motionCameras.delete(message.cameraId);
  const channel = channelOfCamera(tiles, message.cameraId);
  setTileMotion(channel === null ? undefined : tiles.get(channel)?.element, message.active === true);
  send('log', { level: 'info', message: `monitor: motion ${message.active === true ? 'on' : 'off'} channel=${channel ?? '-'}` });
});

on('motion.view', (message) => {
  if (message.action === 'select') {
    const channel = channelOfCamera(tiles, message.cameraId);
    if (channel !== null) viewEvent(motionView.select(view, channel), true);
  } else if (message.action === 'restore') {
    const event = motionView.restore();
    if (event) viewEvent(event, true);
  }
});

// Bedienung (Klick, Taste, Kontextmenü) startet die Bedienpause im Host neu (specs/003 US1.5).
const reportInteraction = createThrottledReporter((kind) => send('user.interaction', { kind }), () => performance.now());
document.addEventListener('pointerdown', () => reportInteraction('pointer'), true);
document.addEventListener('keydown', () => reportInteraction('key'), true);
document.addEventListener('contextmenu', () => reportInteraction('contextmenu'), true);

on('streams.start', () => {
  running = true;
  for (const tile of tiles.values()) tile.start();
});

on('streams.stop', () => {
  running = false;
  for (const tile of tiles.values()) tile.stop();
});

on('visibility', (message) => {
  visible = message.visible !== false;
  noise.setVisible(visible);
  updateClock();
  if (!visible) {
    menu.close();
    viewEvent({ type: 'hidden' });
  }
});

on('network.resume', () => {
  for (const tile of tiles.values()) tile.retryNow();
});

document.getElementById('manage').addEventListener('click', () => send('cameras.manage'));

const menu = createContextMenu(screen, (action, channel) => {
  if (action === 'single') viewEvent({ type: 'select', channel });
  else if (action === 'audio') viewEvent({ type: 'toggleAudio' });
  else if (action === 'sequencer') viewEvent({ type: 'toggleSequencer' });
  else if (action === 'grid') viewEvent({ type: 'back' });
  else if (action === 'snapshot') takeSnapshot(channel);
});

/** @param {EventTarget | null} target */
function channelOf(target) {
  const tile = target instanceof Element ? target.closest('.tile') : null;
  return tile ? Number(tile.dataset.channel) : null;
}

grid.addEventListener('click', (event) => {
  const channel = channelOf(event.target);
  if (view.mode === 'grid' && channel !== null) viewEvent({ type: 'select', channel });
});

grid.addEventListener('dblclick', () => {
  // Der Doppelklick, dessen erster Klick die Einzelansicht geöffnet hat, führt nicht gleich zurück.
  if (view.mode === 'single' && performance.now() - viewEnteredAt > DOUBLE_CLICK_GUARD_MS) viewEvent({ type: 'back' });
});

grid.addEventListener('contextmenu', (event) => {
  event.preventDefault();
  const channel = channelOf(event.target);
  if (channel === null) return;
  menu.open(event.clientX, event.clientY, channel, menuItems(view, { snapshot: canSnapshot(tiles.get(channel)?.state) }));
});

const pinButton = document.getElementById('pin');
pinButton.addEventListener('click', () => send('pin.toggle'));
on('pin.state', (message) => {
  const pinned = message.pinned === true;
  pinButton.setAttribute('aria-pressed', String(pinned));
  pinButton.title = pinned ? 'Lösen' : 'Anheften';
  pinButton.setAttribute('aria-label', pinButton.title);
});
document.getElementById('settings').addEventListener('click', () => send('settings.open'));
document.getElementById('close-single').addEventListener('click', () => viewEvent({ type: 'back' }));
audioButton.addEventListener('click', () => viewEvent({ type: 'toggleAudio' }));
seqButton.addEventListener('click', () => viewEvent({ type: 'toggleSequencer' }));
snapshotButton.addEventListener('click', () => {
  if (view.mode === 'single') takeSnapshot(view.focusedChannel);
});
on('snapshot.saved', (message) => onSnapshotReply('snapshot.saved', message));
on('snapshot.failed', (message) => onSnapshotReply('snapshot.failed', message));

document.addEventListener('keydown', (event) => {
  if (event.defaultPrevented || event.ctrlKey || event.altKey || event.metaKey) return;
  const single = view.mode === 'single';
  if (event.key === 'Escape') {
    // Esc führt aus der Einzelansicht zurück und schließt im Raster das Flyout (contracts/ui-contract.md).
    if (single) viewEvent({ type: 'back' });
    else send('flyout.close');
  } else if (/^[1-9]$/.test(event.key)) {
    viewEvent({ type: 'select', channel: Number(event.key) });
  } else if (event.key === 'ArrowRight' || event.key === 'ArrowLeft') {
    viewEvent({ type: 'step', direction: event.key === 'ArrowRight' ? 1 : -1 });
  } else if (event.key === 'Enter') {
    if (event.target instanceof HTMLButtonElement) return;
    viewEvent({ type: 'enter' });
  } else if (event.key === 'm' || event.key === 'M') {
    viewEvent({ type: 'toggleAudio' });
  } else if (event.key === 's' || event.key === 'S') {
    viewEvent({ type: 'toggleSequencer' });
  } else if (event.key === 'p' || event.key === 'P') {
    if (single) takeSnapshot(view.focusedChannel);
  } else {
    return;
  }
  event.preventDefault();
});

function showBezel() {
  bezel.classList.remove('idle');
  clearTimeout(bezelTimer);
  bezelTimer = setTimeout(() => bezel.classList.add('idle'), BEZEL_IDLE_MS);
}

document.addEventListener('mousemove', showBezel);
document.addEventListener('mouseleave', () => {
  clearTimeout(bezelTimer);
  bezel.classList.add('idle');
});
showBezel();

window.addEventListener('online', () => {
  for (const tile of tiles.values()) tile.retryNow();
});

renderGrid();
updateClock();
send('ready', { hlsVersion: Hls?.version ?? 'unavailable' });
