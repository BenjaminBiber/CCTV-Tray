// Prüft die README: Anker-Links zeigen auf vorhandene Überschriften, Bild- und Dateipfade existieren,
// das Inhaltsverzeichnis nennt jeden ##-Abschnitt.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync, existsSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '../../../..');
const readme = readFileSync(join(root, 'README.md'), 'utf8');
const text = readme.replace(/```[\s\S]*?```/g, '');

// GitHub-Anker: klein, Satzzeichen weg, Leerzeichen zu Bindestrichen (Umlaute bleiben).
function slug(heading) {
  return heading.trim().toLowerCase().replace(/[^\p{L}\p{N}\s_-]/gu, '').replace(/\s/g, '-');
}

const headings = [...text.matchAll(/^#{1,6}\s+(.+)$/gm)].map((m) => slug(m[1]));
const sections = [...text.matchAll(/^##\s+(.+)$/gm)].map((m) => m[1].trim());
const links = [
  ...[...text.matchAll(/\]\(([^)\s]+)\)/g)].map((m) => m[1]),
  ...[...text.matchAll(/\b(?:src|srcset|href)="([^"]+)"/g)].map((m) => m[1]),
];
const local = links.filter((l) => !/^[a-z]+:/i.test(l));

test('README beginnt mit dem Logo als <picture>', () => {
  assert.match(readme, /^<p align="center">\s*<picture>/);
  assert.match(readme, /prefers-color-scheme: dark\)" srcset="docs\/logo-dark\.png"/);
  assert.match(readme, /prefers-color-scheme: light\)" srcset="docs\/logo-light\.png"/);
  assert.match(readme, /alt="CCTV Tray"/);
});

test('Anker-Links zeigen auf vorhandene Überschriften', () => {
  const anchors = local.filter((l) => l.startsWith('#'));
  assert.ok(anchors.length > 0);
  for (const a of anchors) assert.ok(headings.includes(a.slice(1)), `Anker fehlt: ${a}`);
});

test('Inhaltsverzeichnis verlinkt jeden ##-Abschnitt', () => {
  for (const s of sections.filter((s) => s !== 'Inhalt')) {
    assert.ok(local.includes(`#${slug(s)}`), `nicht im Inhaltsverzeichnis: ${s}`);
  }
});

test('Pflichtabschnitte vorhanden', () => {
  for (const s of ['Features', 'Screenshots', 'Installation', 'Bedienung', 'Eigene Kamera streamen',
    'Konfiguration', 'Entwicklung', 'Lizenz und Drittkomponenten']) {
    assert.ok(sections.includes(s), `Abschnitt fehlt: ${s}`);
  }
});

test('Bild- und Dateipfade existieren', () => {
  const paths = local.filter((l) => !l.startsWith('#')).map((l) => l.split('#')[0]);
  assert.ok(paths.length > 0);
  for (const p of paths) assert.ok(existsSync(join(root, p)), `Pfad fehlt: ${p}`);
});
