import { test } from 'node:test';
import assert from 'node:assert/strict';
import { initialView, reduceView } from '../wwwroot/js/view-state.js';

const channels = [1, 2, 3];
const single = (channel, extra = {}) => ({ mode: 'single', focusedChannel: channel, audioOn: false, sequencer: false, ...extra });

test('Start ist Raster, stumm, ohne Sequencer', () => {
  assert.deepEqual(initialView(), { mode: 'grid', focusedChannel: null, audioOn: false, sequencer: false });
});

test('Klick bzw. Taste n öffnet die Einzelansicht des Kanals', () => {
  assert.deepEqual(reduceView(initialView(), { type: 'select', channel: 2, channels }), single(2));
});

test('Enter im Raster öffnet den ersten Kanal', () => {
  assert.deepEqual(reduceView(initialView(), { type: 'enter', channels: [3, 2] }), single(2));
});

test('Enter in der Einzelansicht ändert nichts', () => {
  const state = single(3);
  assert.equal(reduceView(state, { type: 'enter', channels }), state);
});

test('Kanal ohne Kamera wird ignoriert', () => {
  const grid = initialView();
  assert.equal(reduceView(grid, { type: 'select', channel: 7, channels }), grid);
  const state = single(1);
  assert.equal(reduceView(state, { type: 'select', channel: 7, channels }), state);
});

test('Pfeile wechseln mit Umlauf', () => {
  assert.deepEqual(reduceView(single(2), { type: 'step', direction: 1, channels }), single(3));
  assert.deepEqual(reduceView(single(3), { type: 'step', direction: 1, channels }), single(1));
  assert.deepEqual(reduceView(single(1), { type: 'step', direction: -1, channels }), single(3));
});

test('Pfeile im Raster ändern nichts', () => {
  const grid = initialView();
  assert.equal(reduceView(grid, { type: 'step', direction: 1, channels }), grid);
});

test('Esc/Doppelklick führt zurück ins Raster und schaltet Ton und Sequencer aus', () => {
  assert.deepEqual(reduceView(single(2, { audioOn: true, sequencer: true }), { type: 'back' }), initialView());
});

test('Esc im Raster ändert die Ansicht nicht (main.js schließt dann das Flyout)', () => {
  const grid = initialView();
  assert.equal(reduceView(grid, { type: 'back' }), grid);
});

test('Ton nur in der Einzelansicht umschaltbar', () => {
  const grid = initialView();
  assert.equal(reduceView(grid, { type: 'toggleAudio' }), grid);
  const on = reduceView(single(1), { type: 'toggleAudio' });
  assert.equal(on.audioOn, true);
  assert.equal(reduceView(on, { type: 'toggleAudio' }).audioOn, false);
});

test('Kanalwechsel schaltet den Ton aus und stoppt den Sequencer', () => {
  const state = single(1, { audioOn: true, sequencer: true });
  assert.deepEqual(reduceView(state, { type: 'step', direction: 1, channels }), single(2));
  assert.deepEqual(reduceView(state, { type: 'select', channel: 3, channels }), single(3));
});

test('Unsichtbares Flyout schaltet den Ton aus', () => {
  assert.deepEqual(reduceView(single(1, { audioOn: true }), { type: 'hidden' }), single(1));
});

test('Sequencer nur in der Einzelansicht', () => {
  const grid = initialView();
  assert.equal(reduceView(grid, { type: 'toggleSequencer' }), grid);
  assert.equal(reduceView(single(1), { type: 'toggleSequencer' }).sequencer, true);
});

test('Entfernte fokussierte Kamera führt zurück ins Raster', () => {
  assert.deepEqual(reduceView(single(3, { audioOn: true }), { type: 'channels', channels: [1, 2] }), initialView());
  const state = single(2);
  assert.equal(reduceView(state, { type: 'channels', channels: [1, 2] }), state);
});
