import { test } from 'node:test';
import assert from 'node:assert/strict';

test('Laufzeit stellt structuredClone bereit', () => {
  assert.equal(typeof structuredClone, 'function');
});
