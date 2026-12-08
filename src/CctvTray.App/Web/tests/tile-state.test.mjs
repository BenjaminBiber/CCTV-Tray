import { test } from 'node:test';
import assert from 'node:assert/strict';
import { initialTile, reduce, CONNECT_TIMEOUT_MS } from '../wwwroot/js/tile-state.js';

const settings = { stallSeconds: 10, retrySeconds: 30 };

function run(events, start = initialTile(settings)) {
  let state = start;
  let effects = [];
  for (const [type, now] of events) ({ state, effects } = reduce(state, { type }, now));
  return { state, effects };
}

test('idle → connecting bei start mit startHls', () => {
  const { state, effects } = run([['start', 0]]);
  assert.equal(state.status, 'connecting');
  assert.deepEqual(effects, ['startHls']);
});

test('connecting → live beim ersten Frame', () => {
  const { state, effects } = run([['start', 0], ['firstFrame', 500]]);
  assert.equal(state.status, 'live');
  assert.deepEqual(effects, []);
});

test('connecting → nosignal bei fatalem Fehler', () => {
  const { state, effects } = run([['start', 0], ['fatalError', 100]]);
  assert.equal(state.status, 'nosignal');
  assert.deepEqual(effects, ['destroyHls', 'scheduleRetry']);
});

test('connecting bleibt bis knapp vor 15 s und fällt danach auf nosignal', () => {
  assert.equal(run([['start', 0], ['tick', CONNECT_TIMEOUT_MS - 1]]).state.status, 'connecting');
  assert.equal(run([['start', 0], ['tick', CONNECT_TIMEOUT_MS]]).state.status, 'nosignal');
});

test('live → nosignal bei fatalem Fehler', () => {
  assert.equal(run([['start', 0], ['firstFrame', 1], ['fatalError', 2]]).state.status, 'nosignal');
});

test('live bleibt bei regelmäßigen Frames, Stall nach stallSeconds führt zu nosignal', () => {
  const base = [['start', 0], ['firstFrame', 1000], ['frame', 5000]];
  assert.equal(run([...base, ['tick', 14_999]]).state.status, 'live');
  const { state, effects } = run([...base, ['tick', 15_000]]);
  assert.equal(state.status, 'nosignal');
  assert.deepEqual(effects, ['destroyHls', 'scheduleRetry']);
});

test('Stall-Grenze folgt stallSeconds', () => {
  const start = initialTile({ stallSeconds: 5, retrySeconds: 30 });
  assert.equal(run([['start', 0], ['firstFrame', 0], ['tick', 5000]], start).state.status, 'nosignal');
});

test('nosignal → connecting nach retrySeconds', () => {
  const base = [['start', 0], ['fatalError', 1000]];
  assert.equal(run([...base, ['tick', 30_999]]).state.status, 'nosignal');
  const { state, effects } = run([...base, ['tick', 31_000]]);
  assert.equal(state.status, 'connecting');
  assert.deepEqual(effects, ['startHls']);
});

test('nosignal → connecting sofort bei resume (online/Standby)', () => {
  const { state, effects } = run([['start', 0], ['fatalError', 1], ['resume', 2]]);
  assert.equal(state.status, 'connecting');
  assert.deepEqual(effects, ['startHls']);
});

test('resume außerhalb von nosignal ändert nichts', () => {
  assert.equal(run([['start', 0], ['firstFrame', 1], ['resume', 2]]).state.status, 'live');
  assert.equal(run([['resume', 0]]).state.status, 'idle');
});

test('stop führt aus jedem Zustand zu idle', () => {
  const cases = {
    idle: [],
    connecting: [['start', 0]],
    live: [['start', 0], ['firstFrame', 1]],
    nosignal: [['start', 0], ['fatalError', 1]],
  };
  for (const [name, events] of Object.entries(cases)) {
    const { state, effects } = run([...events, ['stop', 10]]);
    assert.equal(state.status, 'idle', name);
    assert.deepEqual(effects, name === 'connecting' || name === 'live' ? ['destroyHls'] : [], name);
  }
});

test('Ereignisse in idle außer start werden ignoriert', () => {
  for (const type of ['firstFrame', 'frame', 'fatalError', 'tick']) {
    assert.deepEqual(run([[type, 99_999]]).effects, []);
    assert.equal(run([[type, 99_999]]).state.status, 'idle');
  }
});
