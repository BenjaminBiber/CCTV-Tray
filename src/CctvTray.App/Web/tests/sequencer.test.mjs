import { test } from 'node:test';
import assert from 'node:assert/strict';
import { nextChannel, intervalMs, createSequencer } from '../wwwroot/js/sequencer.js';
import { initialView, reduceView } from '../wwwroot/js/view-state.js';

const channels = [1, 2, 3, 4];
const states = (map) => new Map(Object.entries(map).map(([channel, state]) => [Number(channel), state]));

test('nextChannel nimmt den nächsten Kanal mit Umlauf', () => {
  const live = states({ 1: 'live', 2: 'live', 3: 'live', 4: 'live' });
  assert.equal(nextChannel(channels, live, 1), 2);
  assert.equal(nextChannel(channels, live, 4), 1);
});

test('nextChannel überspringt nosignal', () => {
  const some = states({ 1: 'live', 2: 'nosignal', 3: 'nosignal', 4: 'live' });
  assert.equal(nextChannel(channels, some, 1), 4);
  assert.equal(nextChannel(channels, some, 4), 1);
});

test('nextChannel überspringt nur nosignal, nicht connecting', () => {
  const connecting = states({ 1: 'live', 2: 'connecting', 3: 'live', 4: 'live' });
  assert.equal(nextChannel(channels, connecting, 1), 2);
});

test('nextChannel: alle anderen offline → bleibt stehen', () => {
  const offline = states({ 1: 'live', 2: 'nosignal', 3: 'nosignal', 4: 'nosignal' });
  assert.equal(nextChannel(channels, offline, 1), null);
});

test('nextChannel: alle offline → bleibt stehen', () => {
  const offline = states({ 1: 'nosignal', 2: 'nosignal', 3: 'nosignal', 4: 'nosignal' });
  assert.equal(nextChannel(channels, offline, 2), null);
});

test('nextChannel: einzige Kamera → bleibt stehen', () => {
  assert.equal(nextChannel([1], states({ 1: 'live' }), 1), null);
});

test('nextChannel: Kanal ohne Zustand gilt als erreichbar, unsortierte Kanäle werden sortiert', () => {
  assert.equal(nextChannel([3, 1, 2], states({}), 1), 2);
  assert.equal(nextChannel([], states({}), 1), null);
});

test('nextChannel: aktueller Kanal unbekannt → erster erreichbarer Kanal', () => {
  const some = states({ 1: 'nosignal', 2: 'live', 3: 'live', 4: 'live' });
  assert.equal(nextChannel(channels, some, 9), 2);
});

test('intervalMs rechnet Sekunden um und begrenzt auf 3–120 s', () => {
  assert.equal(intervalMs(10), 10_000);
  assert.equal(intervalMs(undefined), 10_000);
  assert.equal(intervalMs(1), 3_000);
  assert.equal(intervalMs(500), 120_000);
});

function fakeTimers() {
  const active = new Map();
  let nextId = 1;
  return {
    setInterval: (callback, ms) => { active.set(nextId, { callback, ms }); return nextId++; },
    clearInterval: (id) => { active.delete(id); },
    active,
    fire: () => { for (const { callback } of [...active.values()]) callback(); },
  };
}

test('Timer-Hülle ruft onAdvance im Intervall mit dem nächsten Kanal', () => {
  const timers = fakeTimers();
  const advanced = [];
  const sequencer = createSequencer({
    intervalSeconds: () => 10,
    getChannels: () => channels,
    getStates: () => states({ 1: 'live', 2: 'live', 3: 'live', 4: 'live' }),
    getCurrent: () => 1,
    onAdvance: (channel) => advanced.push(channel),
    timers,
  });
  sequencer.start();
  assert.equal(sequencer.running, true);
  assert.deepEqual([...timers.active.values()].map((t) => t.ms), [10_000]);
  timers.fire();
  assert.deepEqual(advanced, [2]);
});

test('Timer-Hülle: alle offline → kein onAdvance, Timer läuft weiter', () => {
  const timers = fakeTimers();
  const advanced = [];
  const sequencer = createSequencer({
    intervalSeconds: () => 10,
    getChannels: () => channels,
    getStates: () => states({ 1: 'nosignal', 2: 'nosignal', 3: 'nosignal', 4: 'nosignal' }),
    getCurrent: () => 1,
    onAdvance: (channel) => advanced.push(channel),
    timers,
  });
  sequencer.start();
  timers.fire();
  assert.deepEqual(advanced, []);
  assert.equal(sequencer.running, true);
});

test('Timer-Hülle: stop beendet den Timer, start ist idempotent', () => {
  const timers = fakeTimers();
  const sequencer = createSequencer({
    intervalSeconds: () => 10,
    getChannels: () => channels,
    getStates: () => states({}),
    getCurrent: () => 1,
    onAdvance: () => {},
    timers,
  });
  sequencer.start();
  sequencer.start();
  assert.equal(timers.active.size, 1);
  sequencer.stop();
  assert.equal(sequencer.running, false);
  assert.equal(timers.active.size, 0);
  sequencer.stop();
});

test('Timer-Hülle: Intervall wird beim Start gelesen, restart übernimmt ein neues', () => {
  const timers = fakeTimers();
  let seconds = 10;
  const sequencer = createSequencer({
    intervalSeconds: () => seconds,
    getChannels: () => channels,
    getStates: () => states({}),
    getCurrent: () => 1,
    onAdvance: () => {},
    timers,
  });
  sequencer.start();
  seconds = 20;
  sequencer.restart();
  assert.deepEqual([...timers.active.values()].map((t) => t.ms), [20_000]);
});

test('Timer-Hülle: pausiert, solange paused() wahr ist', () => {
  const timers = fakeTimers();
  const advanced = [];
  let paused = true;
  const sequencer = createSequencer({
    intervalSeconds: () => 10,
    getChannels: () => channels,
    getStates: () => states({}),
    getCurrent: () => 1,
    paused: () => paused,
    onAdvance: (channel) => advanced.push(channel),
    timers,
  });
  sequencer.start();
  timers.fire();
  assert.deepEqual(advanced, []);
  paused = false;
  timers.fire();
  assert.deepEqual(advanced, [2]);
});

// Zusammenspiel mit dem Ansichtszustand (FR-040)
const single = (channel, extra = {}) => ({ mode: 'single', focusedChannel: channel, audioOn: false, sequencer: false, ...extra });

test('view-state: advance wechselt den Kanal, Sequencer bleibt an, Ton beginnt stumm', () => {
  const running = single(1, { sequencer: true, audioOn: true });
  assert.deepEqual(reduceView(running, { type: 'advance', channel: 3, channels }), single(3, { sequencer: true }));
});

test('view-state: advance ohne laufenden Sequencer, im Raster oder auf unbekannten Kanal ändert nichts', () => {
  const stopped = single(1);
  assert.equal(reduceView(stopped, { type: 'advance', channel: 2, channels }), stopped);
  const grid = initialView();
  assert.equal(reduceView(grid, { type: 'advance', channel: 2, channels }), grid);
  const running = single(1, { sequencer: true });
  assert.equal(reduceView(running, { type: 'advance', channel: 9, channels }), running);
});

test('Stopp bei manueller Wahl und beim Zurück ins Raster', () => {
  const running = single(1, { sequencer: true });
  assert.equal(reduceView(running, { type: 'select', channel: 2, channels }).sequencer, false);
  assert.equal(reduceView(running, { type: 'step', direction: 1, channels }).sequencer, false);
  assert.equal(reduceView(running, { type: 'select', channel: 1, channels }).sequencer, false);
  assert.equal(reduceView(running, { type: 'back' }).sequencer, false);
});
