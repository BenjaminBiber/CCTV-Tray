import { test } from 'node:test';
import assert from 'node:assert/strict';
import { channelLabel, timestamp, overlayText } from '../wwwroot/js/osd-format.js';

test('Kanal zweistellig, Name in Großbuchstaben', () => {
  assert.equal(channelLabel(1, 'Ziegen'), 'CAM 01 ZIEGEN');
  assert.equal(channelLabel(9, '  Hof Süd '), 'CAM 09 HOF SÜD');
  assert.equal(channelLabel(12, 'x'), 'CAM 12 X');
});

test('ohne Namen nur der Kanal', () => {
  assert.equal(channelLabel(3), 'CAM 03');
  assert.equal(channelLabel(3, '   '), 'CAM 03');
});

test('Zeitstempel TT.MM.JJJJ HH:MM:SS in Ortszeit', () => {
  assert.equal(timestamp(new Date(2026, 11, 8, 14, 3, 27)), '08.12.2026 14:03:27');
  assert.equal(timestamp(new Date(2027, 0, 1, 0, 0, 0)), '01.01.2027 00:00:00');
});

test('Overlay-Texte je Zustand', () => {
  assert.equal(overlayText('connecting'), 'CONNECTING…');
  assert.equal(overlayText('nosignal'), 'NO SIGNAL');
  assert.equal(overlayText('live'), null);
  assert.equal(overlayText('idle'), null);
});
