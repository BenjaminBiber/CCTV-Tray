import { test } from 'node:test';
import assert from 'node:assert/strict';
import { PROXY_ORIGIN, toProxy } from '../wwwroot/js/proxy-url.js';

// Dieselben Fälle stehen in tests/CctvTray.Core.Tests/Playback/ProxyUrlTests.cs.
const cases = [
  ['https://hofkamera.weidezaun.net/hls/cam1/index.m3u8', 'https://proxy.cctv.invalid/https/hofkamera.weidezaun.net/hls/cam1/index.m3u8'],
  ['https://hofkamera.weidezaun.net/hls/cam1/video1_stream.m3u8?session=abc', 'https://proxy.cctv.invalid/https/hofkamera.weidezaun.net/hls/cam1/video1_stream.m3u8?session=abc'],
  ['http://192.168.1.20:8888/live/cam/index.m3u8', 'https://proxy.cctv.invalid/http/192.168.1.20:8888/live/cam/index.m3u8'],
  ['http://[::1]:8080/a.m3u8', 'https://proxy.cctv.invalid/http/[::1]:8080/a.m3u8'],
  ['https://example.com/my%20cam/index.m3u8', 'https://proxy.cctv.invalid/https/example.com/my%20cam/index.m3u8'],
  ['https://example.com/a/b.m3u8?session=abc&x=1', 'https://proxy.cctv.invalid/https/example.com/a/b.m3u8?session=abc&x=1'],
  ['https://Example.COM/Stream.m3u8', 'https://proxy.cctv.invalid/https/example.com/Stream.m3u8'],
  ['https://example.com:8443/a.m3u8', 'https://proxy.cctv.invalid/https/example.com:8443/a.m3u8'],
  ['https://example.com', 'https://proxy.cctv.invalid/https/example.com/'],
];

for (const [original, expected] of cases) {
  test(`toProxy bildet ${original} ab`, () => {
    assert.equal(toProxy(original), expected);
  });
}

test('PROXY_ORIGIN ist der virtuelle Proxy-Host', () => {
  assert.equal(PROXY_ORIGIN, 'https://proxy.cctv.invalid');
});

test('toProxy wandelt IDN in Punycode', () => {
  assert.equal(
    toProxy('https://bücher.example/a.m3u8'),
    'https://proxy.cctv.invalid/https/xn--bcher-kva.example/a.m3u8',
  );
});

test('toProxy lässt das Fragment weg', () => {
  assert.equal(toProxy('https://example.com/a.m3u8#frag'), 'https://proxy.cctv.invalid/https/example.com/a.m3u8');
});

test('toProxy lehnt andere Schemata ab', () => {
  assert.throws(() => toProxy('ftp://example.com/a'), TypeError);
  assert.throws(() => toProxy('file:///C:/a.m3u8'), TypeError);
});

test('toProxy lehnt relative und ungültige URLs ab', () => {
  assert.throws(() => toProxy('/a.m3u8'), TypeError);
  assert.throws(() => toProxy('kein url'), TypeError);
});
