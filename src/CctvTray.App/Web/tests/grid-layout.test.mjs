import { test } from 'node:test';
import assert from 'node:assert/strict';
import { layoutFor } from '../wwwroot/js/grid-layout.js';

test('0 Kameras ergeben leeren Zustand', () => {
  assert.deepEqual(layoutFor(0), { cols: 0, rows: 0, cells: [] });
});

test('1 Kamera ergibt 1×1', () => {
  assert.deepEqual(layoutFor(1), { cols: 1, rows: 1, cells: [1] });
});

test('2 Kameras ergeben 2×1', () => {
  assert.deepEqual(layoutFor(2), { cols: 2, rows: 1, cells: [1, 2] });
});

test('3 Kameras ergeben 2×2 mit einer leeren Zelle', () => {
  assert.deepEqual(layoutFor(3), { cols: 2, rows: 2, cells: [1, 2, 3, null] });
});

test('4 Kameras ergeben 2×2', () => {
  assert.deepEqual(layoutFor(4), { cols: 2, rows: 2, cells: [1, 2, 3, 4] });
});

test('5 Kameras ergeben 3×3 mit 4 leeren Zellen', () => {
  const layout = layoutFor(5);
  assert.equal(layout.cols, 3);
  assert.equal(layout.rows, 3);
  assert.deepEqual(layout.cells, [1, 2, 3, 4, 5, null, null, null, null]);
});

test('9 Kameras ergeben volles 3×3', () => {
  assert.deepEqual(layoutFor(9), { cols: 3, rows: 3, cells: [1, 2, 3, 4, 5, 6, 7, 8, 9] });
});

test('12 Kameras ergeben 3×3 mit den Kanälen 1–9', () => {
  assert.deepEqual(layoutFor(12), { cols: 3, rows: 3, cells: [1, 2, 3, 4, 5, 6, 7, 8, 9] });
});
