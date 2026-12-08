// Rasteraufteilung nach Kameraanzahl (data-model.md › 6.4 GridLayout).

const MAX_CELLS = 9;

/**
 * Liefert das Raster für n Kameras.
 * @param {number} n Anzahl konfigurierter Kameras
 * @returns {{cols: number, rows: number, cells: (number|null)[]}} Kanäle 1-basiert, null = leere Zelle
 */
export function layoutFor(n) {
  const count = Math.max(0, Math.floor(Number(n) || 0));
  if (count === 0) return { cols: 0, rows: 0, cells: [] };

  let cols;
  let rows;
  if (count === 1) [cols, rows] = [1, 1];
  else if (count === 2) [cols, rows] = [2, 1];
  else if (count <= 4) [cols, rows] = [2, 2];
  else [cols, rows] = [3, 3];

  const shown = Math.min(count, MAX_CELLS);
  const cells = Array.from({ length: cols * rows }, (_, i) => (i < shown ? i + 1 : null));
  return { cols, rows, cells };
}
