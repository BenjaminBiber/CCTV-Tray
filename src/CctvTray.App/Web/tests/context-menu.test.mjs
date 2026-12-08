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

test('Snapshot ist ohne Freigabe deaktiviert, der Sequencer ist verfügbar', () => {
  const items = menuItems({ mode: 'single', audioOn: false, sequencer: false });
  assert.equal(items[0].disabled, true);
  assert.equal(items[2].disabled, false);
  assert.equal(menuItems({ mode: 'single', audioOn: false, sequencer: false }, { snapshot: true })[0].disabled, false);
  assert.equal(menuItems({ mode: 'single', audioOn: false, sequencer: false }, { sequencer: false })[2].disabled, true);
});

test('Sequencer-Eintrag wechselt zwischen an und aus', () => {
  assert.equal(menuItems({ mode: 'single', audioOn: false, sequencer: false })[2].label, 'Sequencer an');
  assert.equal(menuItems({ mode: 'single', audioOn: false, sequencer: true })[2].label, 'Sequencer aus');
});
