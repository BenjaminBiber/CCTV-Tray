import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createNoise, WIDTH, HEIGHT, FRAME_MS } from '../wwwroot/js/noise.js';

function fakeClock() {
  const timers = new Map();
  let next = 1;
  return {
    timers,
    setInterval(fn, ms) { timers.set(next, { fn, ms }); return next++; },
    clearInterval(id) { timers.delete(id); },
    fire() { for (const { fn } of [...timers.values()]) fn(); },
  };
}

function fakeCanvas() {
  const drawn = [];
  return { width: 0, height: 0, drawn, getContext: () => ({ putImageData: (image) => drawn.push(image) }) };
}

const createImageData = (width, height) => ({ data: new Uint8ClampedArray(width * height * 4) });

test('ohne Abonnent läuft der Generator nicht', () => {
  const clock = fakeClock();
  const noise = createNoise({ ...clock, createImageData });
  assert.equal(noise.running, false);
  assert.equal(clock.timers.size, 0);
});

test('ein Abonnent startet den Generator mit ~20 fps auf 160×90', () => {
  const clock = fakeClock();
  const noise = createNoise({ ...clock, createImageData, random: () => 0.5 });
  const canvas = fakeCanvas();

  noise.subscribe(canvas);

  assert.equal(noise.running, true);
  assert.equal([...clock.timers.values()][0].ms, FRAME_MS);
  assert.equal(1000 / FRAME_MS, 20);
  assert.equal(canvas.width, WIDTH);
  assert.equal(canvas.height, HEIGHT);
  assert.equal(canvas.drawn.length, 1, 'erstes Bild sofort');
  clock.fire();
  assert.equal(canvas.drawn.length, 2);
  const data = canvas.drawn[1].data;
  assert.deepEqual([...data.slice(0, 4)], [127, 127, 127, 255]);
});

test('alle Abonnenten erhalten dasselbe Bild, ein Timer für alle', () => {
  const clock = fakeClock();
  const noise = createNoise({ ...clock, createImageData });
  const a = fakeCanvas();
  const b = fakeCanvas();
  noise.subscribe(a);
  noise.subscribe(b);
  clock.fire();
  assert.equal(clock.timers.size, 1);
  assert.equal(a.drawn.at(-1), b.drawn.at(-1));
});

test('nach der letzten Abmeldung stoppt der Generator; doppelte Abmeldung ist unschädlich', () => {
  const clock = fakeClock();
  const noise = createNoise({ ...clock, createImageData });
  const a = noise.subscribe(fakeCanvas());
  const b = noise.subscribe(fakeCanvas());
  a();
  assert.equal(noise.running, true);
  b();
  b();
  assert.equal(noise.running, false);
  assert.equal(clock.timers.size, 0);
});

test('unsichtbar pausiert, sichtbar setzt fort', () => {
  const clock = fakeClock();
  const noise = createNoise({ ...clock, createImageData });
  noise.subscribe(fakeCanvas());
  noise.setVisible(false);
  assert.equal(noise.running, false);
  noise.setVisible(true);
  assert.equal(noise.running, true);
});

test('unsichtbar startet auch ein neuer Abonnent nichts', () => {
  const clock = fakeClock();
  const noise = createNoise({ ...clock, createImageData });
  noise.setVisible(false);
  noise.subscribe(fakeCanvas());
  assert.equal(noise.running, false);
});
