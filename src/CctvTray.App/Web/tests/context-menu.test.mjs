import { test } from 'node:test';
import assert from 'node:assert/strict';
import { menuItems } from '../wwwroot/js/context-menu.js';

test('Raster: Einzelansicht und Snapshot', () => {
  assert.deepEqual(menuItems({ mode: 'grid', audioOn: false, sequencer: false }).map((i) => i.action), ['single', 'snapshot']);
});

test('Einzelansicht: Snapshot, Ton, Sequencer, Zurück zum Raster', () => {
  const items = menuItems({ mode: 'single', audioOn: true, sequencer: false });
  assert.deepEqual(items.map((i) => i.action), ['snapshot', 'audio', 'sequencer', 'grid']);
  assert.equal(items[1].label, 'Ton aus');
});

test('Snapshot und Sequencer sind ohne Freigabe deaktiviert', () => {
  const items = menuItems({ mode: 'single', audioOn: false, sequencer: false });
  assert.equal(items[0].disabled, true);
  assert.equal(items[2].disabled, true);
  assert.equal(menuItems({ mode: 'single', audioOn: false, sequencer: false }, { snapshot: true, sequencer: true })[2].disabled, false);
});
