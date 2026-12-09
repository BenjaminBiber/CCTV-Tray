import test from 'node:test';
import assert from 'node:assert/strict';
import { setTileMotion, createThrottledReporter, createMotionView, channelOfCamera } from '../wwwroot/js/motion.js';
import { initialView, reduceView } from '../wwwroot/js/view-state.js';

function fakeElement() {
  const classes = new Set();
  return {
    classes,
    classList: { toggle: (name, force) => (force ? classes.add(name) : classes.delete(name)) },
  };
}

test('setTileMotion setzt und entfernt die Klasse motion', () => {
  const tile = fakeElement();
  setTileMotion(tile, true);
  assert.ok(tile.classes.has('motion'));
  setTileMotion(tile, false);
  assert.ok(!tile.classes.has('motion'));
  setTileMotion(undefined, true);
});

test('user.interaction höchstens einmal pro Sekunde', () => {
  let t = 0;
  const sent = [];
  const report = createThrottledReporter((kind) => sent.push(kind), () => t);
  assert.equal(report('pointer'), true);
  t = 999;
  assert.equal(report('key'), false);
  t = 1000;
  assert.equal(report('contextmenu'), true);
  assert.deepEqual(sent, ['pointer', 'contextmenu']);
});

test('motion-select merkt die erste Ansicht, motion-restore stellt sie her', () => {
  const channels = [1, 2, 3];
  const motion = createMotionView();
  let view = initialView();
  view = reduceView(view, { ...motion.select(view, 2), channels });
  assert.deepEqual(view, { mode: 'single', focusedChannel: 2, audioOn: false, sequencer: false });
  view = reduceView(view, { ...motion.select(view, 3), channels });
  assert.equal(view.focusedChannel, 3);
  view = reduceView(view, { ...motion.restore(), channels });
  assert.deepEqual(view, initialView());
  assert.equal(motion.restore(), null);
});

test('motion-restore kehrt zur vorherigen Einzelansicht zurück', () => {
  const channels = [1, 2];
  const motion = createMotionView();
  const before = { mode: 'single', focusedChannel: 1, audioOn: true, sequencer: false };
  let view = reduceView(before, { ...motion.select(before, 2), channels });
  view = reduceView(view, { ...motion.restore(), channels });
  assert.deepEqual(view, { mode: 'single', focusedChannel: 1, audioOn: false, sequencer: false });
});

test('motion-restore ins Raster, wenn der Kanal verschwunden ist', () => {
  const before = { mode: 'single', focusedChannel: 4, audioOn: false, sequencer: false };
  assert.deepEqual(reduceView(before, { type: 'motion-restore', previous: before, channels: [1] }), initialView());
});

test('clear verwirft die gemerkte Ansicht', () => {
  const motion = createMotionView();
  motion.select(initialView(), 1);
  motion.clear();
  assert.equal(motion.restore(), null);
});

test('channelOfCamera findet den Kanal', () => {
  const tiles = new Map([[1, { camera: { id: 'a' } }], [2, { camera: { id: 'b' } }]]);
  assert.equal(channelOfCamera(tiles, 'b'), 2);
  assert.equal(channelOfCamera(tiles, 'x'), null);
});
