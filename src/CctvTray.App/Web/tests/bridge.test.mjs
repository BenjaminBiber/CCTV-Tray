import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createBridge, send, on, VERSION } from '../wwwroot/js/bridge.js';

function fakeTransport() {
  const sent = [];
  let listener;
  return {
    sent,
    postMessage(message) { sent.push(message); },
    addEventListener(type, l) { assert.equal(type, 'message'); listener = l; },
    receive(data) { listener({ data }); },
  };
}

test('send ergänzt v und type und übernimmt die Felder flach', () => {
  const transport = fakeTransport();
  const bridge = createBridge(transport);

  assert.equal(bridge.send('tile.state', { channel: 2, state: 'live' }), true);

  assert.deepEqual(transport.sent, [{ channel: 2, state: 'live', v: VERSION, type: 'tile.state' }]);
});

test('send ohne Payload sendet nur v und type', () => {
  const transport = fakeTransport();
  createBridge(transport).send('pin.toggle');
  assert.deepEqual(transport.sent, [{ v: 1, type: 'pin.toggle' }]);
});

test('Payload kann type und v nicht überschreiben', () => {
  const transport = fakeTransport();
  createBridge(transport).send('ready', { type: 'x', v: 9, hlsVersion: '1.6.2' });
  assert.deepEqual(transport.sent, [{ type: 'ready', v: 1, hlsVersion: '1.6.2' }]);
});

test('send ohne Transport sendet nichts und wirft nicht', () => {
  assert.equal(createBridge(undefined).send('ready'), false);
});

test('send verlangt einen Typ', () => {
  assert.throws(() => createBridge(fakeTransport()).send(''), TypeError);
});

test('on erhält Nachrichten seines Typs', () => {
  const transport = fakeTransport();
  const bridge = createBridge(transport);
  const received = [];
  bridge.on('visibility', (m) => received.push(m));

  transport.receive({ v: 1, type: 'visibility', visible: false });
  transport.receive({ v: 1, type: 'streams.stop' });

  assert.deepEqual(received, [{ v: 1, type: 'visibility', visible: false }]);
});

test('unbekannte Typen, andere Versionen und Nicht-Objekte werden ignoriert', () => {
  const bridge = createBridge(fakeTransport());
  let calls = 0;
  bridge.on('config', () => calls++);

  assert.equal(bridge.dispatch({ v: 1, type: 'gibt.es.nicht' }), false);
  assert.equal(bridge.dispatch({ v: 2, type: 'config' }), false);
  assert.equal(bridge.dispatch({ type: 'config' }), false);
  assert.equal(bridge.dispatch('config'), false);
  assert.equal(bridge.dispatch(null), false);
  assert.equal(calls, 0);
});

test('Abmelden entfernt den Handler', () => {
  const bridge = createBridge(fakeTransport());
  let calls = 0;
  const off = bridge.on('streams.start', () => calls++);

  bridge.dispatch({ v: 1, type: 'streams.start' });
  off();
  bridge.dispatch({ v: 1, type: 'streams.start' });

  assert.equal(calls, 1);
});

test('ein fehlerhafter Handler stoppt die anderen nicht und wird geloggt', () => {
  const transport = fakeTransport();
  const bridge = createBridge(transport);
  let second = 0;
  bridge.on('network.resume', () => { throw new Error('kaputt'); });
  bridge.on('network.resume', () => second++);

  assert.equal(bridge.dispatch({ v: 1, type: 'network.resume' }), true);

  assert.equal(second, 1);
  assert.equal(transport.sent.length, 1);
  assert.equal(transport.sent[0].type, 'log');
  assert.equal(transport.sent[0].level, 'error');
  assert.match(transport.sent[0].message, /network\.resume.*kaputt/);
});

test('Modul-Exporte funktionieren ohne WebView', () => {
  assert.equal(send('ready'), false);
  const off = on('config', () => {});
  assert.equal(typeof off, 'function');
});
