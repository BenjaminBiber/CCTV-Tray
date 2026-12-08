// Prüfseite für Stream-Proxy und Bridge (nur im Debug-Build ausgeliefert).
// Start: CCTVTray.exe --dev-proxy-check; das Ergebnis steht im Log (Präfix "proxy-check:").
import { toProxy } from '../js/proxy-url.js';
import { send } from '../js/bridge.js';

const CAMERA = 'https://hofkamera.weidezaun.net/hls/cam1/index.m3u8';
const FORBIDDEN = 'https://example.com/hls/index.m3u8';
const FOREIGN_PAGE = 'https://example.com/';

const list = document.getElementById('results');
let passed = true;

function report(name, ok, detail) {
  passed &&= ok;
  const item = document.createElement('li');
  item.textContent = `${name}: ${ok ? 'OK' : 'FAILED'} – ${detail}`;
  if (!ok) item.className = 'failed';
  list.append(item);
  send('log', { level: ok ? 'info' : 'error', message: `proxy-check: ${item.textContent}` });
}

async function check(name, run) {
  try {
    const [ok, detail] = await run();
    report(name, ok, detail);
  } catch (error) {
    report(name, false, `${error?.name}: ${error?.message}`);
  }
}

const delay = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

await check('direct fetch without proxy is blocked by CORS', async () => {
  try {
    const response = await fetch(CAMERA, { cache: 'no-store' });
    return [false, `unexpected status ${response.status}`];
  } catch (error) {
    return [error instanceof TypeError, `${error.name}: ${error.message}`];
  }
});

await check('allowed camera via toProxy', async () => {
  const url = toProxy(CAMERA);
  const response = await fetch(url, { cache: 'no-store' });
  const text = await response.text();
  const firstLine = text.split('\n', 1)[0].trim();
  return [response.status === 200 && text.startsWith('#EXTM3U'),
    `GET ${url} → ${response.status}, Content-Type ${response.headers.get('content-type')}, first line "${firstLine}"`];
});

await check('host outside whitelist', async () => {
  const url = toProxy(FORBIDDEN);
  const response = await fetch(url, { cache: 'no-store' });
  return [response.status === 403, `GET ${url} → ${response.status}, X-Cctv-Error ${response.headers.get('x-cctv-error')}`];
});

await check('POST is rejected', async () => {
  const response = await fetch(toProxy(CAMERA), { method: 'POST', body: 'x' });
  return [response.status === 405, `POST → ${response.status}`];
});

await check('unknown bridge message type', async () => {
  send('proxy-check.unknown', { note: 'must be logged and ignored by the host' });
  return [true, 'sent type "proxy-check.unknown" (host log must show it as ignored)'];
});

await check('navigation to foreign page is cancelled', async () => {
  const before = location.href;
  location.href = FOREIGN_PAGE;
  await delay(1500);
  return [location.href === before, `still on ${location.href}`];
});

await check('new window is rejected', async () => {
  const opened = window.open(FOREIGN_PAGE, '_blank');
  await delay(500);
  return [opened === null || opened.closed, `window.open returned ${opened === null ? 'null' : 'a window'}`];
});

send('log', { level: passed ? 'info' : 'error', message: `proxy-check: done passed=${passed}` });
