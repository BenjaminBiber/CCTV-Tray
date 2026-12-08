import { test } from 'node:test';
import assert from 'node:assert/strict';
import { appearanceClasses, applyAppearance } from '../wwwroot/js/appearance.js';

test('Standard: alle Effekte an, Look original', () => {
  assert.deepEqual(appearanceClasses(),
    ['fx-scanlines', 'fx-curvature', 'fx-flicker', 'fx-osd', 'fx-glitch', 'look-original']);
});

test('ausgeschaltete Effekte fehlen, Look aus colorLook', () => {
  const classes = appearanceClasses({
    colorLook: 'phosphorGreen', osd: false, scanlines: false, curvature: true, flicker: false, switchGlitch: false,
  });
  assert.deepEqual(classes, ['fx-curvature', 'look-phosphorGreen']);
});

test('unbekannter Look fällt auf original zurück', () => {
  assert.ok(appearanceClasses({ colorLook: 'sepia' }).includes('look-original'));
});

test('applyAppearance ersetzt nur fx- und look-Klassen', () => {
  const names = new Set(['fx-scanlines', 'fx-flicker', 'look-original', 'view-grid']);
  const element = {
    classList: {
      [Symbol.iterator]: () => names[Symbol.iterator](),
      add: (name) => names.add(name),
      remove: (name) => names.delete(name),
    },
  };
  applyAppearance(element, { colorLook: 'blackWhite', flicker: false });
  assert.deepEqual([...names].sort(),
    ['fx-curvature', 'fx-glitch', 'fx-osd', 'fx-scanlines', 'look-blackWhite', 'view-grid']);
});
