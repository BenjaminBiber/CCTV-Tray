import { test } from 'node:test';
import assert from 'node:assert/strict';
import { canSnapshot, snapshotMessage, base64Of, captureFrame } from '../wwwroot/js/snapshot.js';

test('canSnapshot nur im Zustand live', () => {
  assert.equal(canSnapshot('live'), true);
  for (const state of ['idle', 'connecting', 'nosignal', undefined]) assert.equal(canSnapshot(state), false);
});

test('snapshotMessage liefert die OSD-Texte', () => {
  assert.equal(snapshotMessage('snapshot.saved'), 'SNAPSHOT SAVED');
  assert.equal(snapshotMessage('snapshot.failed'), 'SNAPSHOT FAILED');
});

test('base64Of entfernt das Data-URL-Präfix', () => {
  assert.equal(base64Of('data:image/png;base64,iVBOR'), 'iVBOR');
  assert.equal(base64Of('iVBOR'), 'iVBOR');
});

test('captureFrame zeichnet in voller Videoauflösung ohne Filter', async () => {
  const calls = [];
  const context = { filter: 'blur(2px)', drawImage: (...args) => calls.push(args) };
  const canvas = {
    width: 0,
    height: 0,
    getContext: () => context,
    toBlob: (callback, type) => {
      calls.push(['toBlob', type]);
      callback({ type });
    },
  };
  globalThis.FileReader = class {
    readAsDataURL() {
      this.result = 'data:image/png;base64,QUJD';
      this.onload();
    }
  };
  const video = { videoWidth: 1920, videoHeight: 1080 };
  const result = await captureFrame(video, () => canvas);
  assert.deepEqual(result, { pngBase64: 'QUJD', width: 1920, height: 1080 });
  assert.equal(canvas.width, 1920);
  assert.equal(canvas.height, 1080);
  assert.equal(context.filter, 'none');
  assert.deepEqual(calls[0], [video, 0, 0, 1920, 1080]);
  assert.deepEqual(calls[1], ['toBlob', 'image/png']);
  delete globalThis.FileReader;
});

test('captureFrame ohne Videobild schlägt fehl', async () => {
  await assert.rejects(captureFrame({ videoWidth: 0, videoHeight: 0 }, () => ({})));
});
