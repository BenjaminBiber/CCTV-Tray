import { test } from 'node:test';
import assert from 'node:assert/strict';
import { hlsConfig, originalUrlLoader, errorReason } from '../wwwroot/js/hls-setup.js';
import { toProxy } from '../wwwroot/js/proxy-url.js';

class FakeLoader {
  constructor(config) { this.config = config; }
  load(context, config, callbacks) {
    this.callbacks = callbacks;
    callbacks.onSuccess({ url: toProxy(context.url), data: '#EXTM3U', code: 200 }, {}, context, null);
  }
}

test('hlsConfig: Werte aus research.md › R13', () => {
  const config = hlsConfig({ DefaultConfig: { loader: FakeLoader } }, toProxy);
  assert.equal(config.lowLatencyMode, false);
  assert.equal(config.capLevelToPlayerSize, true);
  assert.equal(config.maxBufferLength, 10);
  assert.equal(config.liveSyncDurationCount, 3);
});

test('hlsConfig: Puffer begrenzt, damit vier Streams unter 300 MB bleiben (SC-002)', () => {
  const config = hlsConfig({ DefaultConfig: { loader: FakeLoader } }, toProxy);
  assert.equal(config.backBufferLength, 10);
  assert.equal(config.maxMaxBufferLength, 20);
  assert.equal(config.maxBufferSize, 20 * 1000 * 1000);
  assert.equal(config.enableWorker, false);
});

test('xhrSetup öffnet die Proxy-Adresse', () => {
  const config = hlsConfig({ DefaultConfig: { loader: FakeLoader } }, toProxy);
  const calls = [];
  config.xhrSetup({ open: (...args) => calls.push(args) }, 'https://hofkamera.weidezaun.net/hls/cam1/index.m3u8');
  assert.deepEqual(calls, [['GET', 'https://proxy.cctv.invalid/https/hofkamera.weidezaun.net/hls/cam1/index.m3u8', true]]);
});

test('Loader meldet die Original-URL als Antwort-URL, andere Felder bleiben', () => {
  const Loader = originalUrlLoader(FakeLoader);
  const loader = new Loader({ a: 1 });
  assert.deepEqual(loader.config, { a: 1 });
  let received;
  let errorCallback = () => {};
  loader.load({ url: 'https://cam.example/live/index.m3u8' }, {}, {
    onSuccess: (response) => { received = response; },
    onError: errorCallback,
  });
  assert.deepEqual(received, { url: 'https://cam.example/live/index.m3u8', data: '#EXTM3U', code: 200 });
  assert.equal(loader.callbacks.onError, errorCallback);
});

test('errorReason: HTTP-Status', () => {
  assert.equal(errorReason({ type: 'networkError', details: 'manifestLoadError', response: { code: 404 } }), 'http 404');
});

test('errorReason: Kurzgrund des Proxys hat Vorrang', () => {
  const networkDetails = { getResponseHeader: (name) => (name === 'X-Cctv-Error' ? 'dns' : null) };
  assert.equal(errorReason({ type: 'networkError', details: 'manifestLoadError', response: { code: 502 }, networkDetails }), 'dns');
});

test('errorReason: Codec, Timeout, Netzwerk, Medien', () => {
  assert.equal(errorReason({ type: 'mediaError', details: 'bufferIncompatibleCodecsError' }), 'codec');
  assert.equal(errorReason({ type: 'networkError', details: 'manifestLoadTimeOut' }), 'timeout');
  assert.equal(errorReason({ type: 'networkError', details: 'fragLoadError', response: { code: 0 } }), 'network');
  assert.equal(errorReason({ type: 'mediaError', details: 'bufferStalledError' }), 'media');
  assert.equal(errorReason({}), 'error');
});
