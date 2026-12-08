// Seitensteuerung von preview.html: eine Kachel für die Live-Vorschau im Kameradialog.
// Nutzt dieselbe Kachel wie das Raster; OSD und Effekte sind per CSS aus.
// `config` mit genau einer Kamera, danach `streams.start`/`streams.stop`; Zustände gehen als `tile.state` an den Host.

import { send, on } from './bridge.js';
import { sharedNoise } from './noise.js';
import { createTile } from './tile.js';

const Hls = globalThis.Hls;
const noise = sharedNoise();
const screen = document.getElementById('screen');

/** @type {ReturnType<typeof createTile> | null} */
let tile = null;
let running = false;
let clockTimer = null;

window.addEventListener('error', (event) => {
  send('log', { level: 'error', message: `preview: ${event.message} (${event.filename}:${event.lineno})` });
});

function stopClock() {
  if (clockTimer !== null) clearInterval(clockTimer);
  clockTimer = null;
}

function startClock() {
  if (clockTimer === null) clockTimer = setInterval(() => tile?.tick(new Date()), 1000);
}

on('config', (message) => {
  const camera = Array.isArray(message.cameras) ? message.cameras[0] : undefined;
  tile?.dispose();
  tile = null;
  if (!camera) return;
  tile = createTile(camera, { Hls, send, noise, playback: message.playback ?? {} });
  screen.replaceChildren(tile.element);
  if (running) tile.start();
});

on('streams.start', () => {
  running = true;
  noise.setVisible(true);
  tile?.start();
  startClock();
});

on('streams.stop', () => {
  running = false;
  tile?.stop();
  stopClock();
});

send('ready', { hlsVersion: Hls?.version ?? 'unavailable' });
