// Seitensteuerung von monitor.html (contracts/webview-bridge.md): Raster, Kacheln, Darstellung.

import { send, on } from './bridge.js';
import { layoutFor } from './grid-layout.js';
import { diffCameras } from './camera-diff.js';
import { applyAppearance } from './appearance.js';
import { sharedNoise } from './noise.js';
import { createTile } from './tile.js';

const Hls = globalThis.Hls;
const noise = sharedNoise();
const grid = document.getElementById('grid');
const empty = document.getElementById('empty');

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
    const tile = createTile(camera, { Hls, send, noise, playback });
    next.set(camera.channel, tile);
    if (running) tile.start();
  }
  tiles = next;
  renderGrid();
  send('log', {
    level: 'info',
    message: `monitor: config ${cameras.length} Kameras (neu ${add.length}, behalten ${keep.length}, entfernt ${remove.length})`,
  });
}

on('config', applyConfig);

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
});

on('network.resume', () => {
  for (const tile of tiles.values()) tile.retryNow();
});

document.getElementById('manage').addEventListener('click', () => send('cameras.manage'));

document.addEventListener('keydown', (event) => {
  // Esc schließt das Flyout im Raster; die Einzelansicht fängt Esc später selbst ab (contracts/ui-contract.md).
  if (event.key === 'Escape' && !event.defaultPrevented) {
    send('flyout.close');
  }
});

window.addEventListener('online', () => {
  for (const tile of tiles.values()) tile.retryNow();
});

renderGrid();
updateClock();
send('ready', { hlsVersion: Hls?.version ?? 'unavailable' });
