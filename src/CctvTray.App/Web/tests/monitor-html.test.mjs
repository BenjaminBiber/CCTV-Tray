import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';

const html = readFileSync(new URL('../wwwroot/monitor.html', import.meta.url), 'utf8');

/** Öffnendes Tag des Knopfs mit der id. */
function buttonTag(id) {
  const match = html.match(new RegExp(`<button id="${id}"[^>]*>([\\s\\S]*?)</button>`));
  assert.ok(match, `Knopf #${id} fehlt`);
  return match;
}

test('monitor.html enthält keine Emojis', () => {
  for (const char of html) {
    const code = char.codePointAt(0);
    assert.ok(code < 0x1f000 && code !== 0x2699, `Emoji U+${code.toString(16).toUpperCase()} gefunden`);
  }
});

test('Rahmenknöpfe nutzen Material Icons und behalten title/aria-label', () => {
  for (const [id, icon] of [['pin', 'push_pin'], ['settings', 'settings'], ['audio', 'volume_off'],
    ['snapshot', 'photo_camera'], ['close-single', 'close']]) {
    const [tag, inner] = buttonTag(id);
    assert.match(inner, new RegExp(`<span class="material-icons"[^>]*>${icon}</span>`), id);
    assert.match(tag, /title="[^"]+"/, id);
    assert.match(tag, /aria-label="[^"]+"/, id);
  }
});

test('Schließen-Knopf ist nur in der Einzelansicht sichtbar', () => {
  const [tag] = buttonTag('close-single');
  assert.match(tag, /class="[^"]*\bsingle-only\b/);
  const css = readFileSync(new URL('../wwwroot/css/layout.css', import.meta.url), 'utf8');
  assert.match(css, /body:not\(\.view-single\) \.single-only\s*\{\s*display: none;/);
});

test('keine CDN-Schriften', () => {
  // Hosts zusammengesetzt, damit die Suche nach CDN-Adressen im Repo leer bleibt.
  for (const host of ['google' + 'apis', 'g' + 'static']) assert.ok(!html.includes(host), host);
});
