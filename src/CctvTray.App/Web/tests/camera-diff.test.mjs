import { test } from 'node:test';
import assert from 'node:assert/strict';
import { diffCameras } from '../wwwroot/js/camera-diff.js';

const cam = (channel, id, streamUrl, name = id) => ({ channel, id, name, streamUrl });

test('erste config: alle Kameras neu', () => {
  const next = [cam(1, 'a', 'https://x/a.m3u8'), cam(2, 'b', 'https://x/b.m3u8')];
  assert.deepEqual(diffCameras([], next), { keep: [], add: next, remove: [] });
});

test('unveränderte Kameras bleiben, auch bei neuem Kanal oder Namen', () => {
  const a = cam(1, 'a', 'https://x/a.m3u8');
  const b = cam(2, 'b', 'https://x/b.m3u8');
  const b2 = cam(1, 'b', 'https://x/b.m3u8', 'Neu');
  const result = diffCameras([a, b], [b2]);
  assert.deepEqual(result.keep, [{ previous: b, next: b2 }]);
  assert.deepEqual(result.add, []);
  assert.deepEqual(result.remove, [a]);
});

test('geänderte streamUrl ersetzt die Kachel', () => {
  const a = cam(1, 'a', 'https://x/a.m3u8');
  const a2 = cam(1, 'a', 'https://x/neu.m3u8');
  const result = diffCameras([a], [a2]);
  assert.deepEqual(result, { keep: [], add: [a2], remove: [a] });
});

test('leere config entfernt alles', () => {
  const a = cam(1, 'a', 'https://x/a.m3u8');
  assert.deepEqual(diffCameras([a], []), { keep: [], add: [], remove: [a] });
});
