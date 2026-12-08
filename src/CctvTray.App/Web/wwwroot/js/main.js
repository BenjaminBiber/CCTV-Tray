// Seitensteuerung des Flyouts (monitor.html). Vorerst nur Bereitschaft, Lebenszyklus-Log und Esc;
// Raster, Kacheln und Konfiguration folgen mit T040.
import { send, on } from './bridge.js';

for (const type of ['streams.start', 'streams.stop', 'visibility']) {
  on(type, (message) => send('log', { level: 'debug', message: `web: ${type} ${JSON.stringify(message)}` }));
}

document.addEventListener('keydown', (event) => {
  // Esc schließt das Flyout im Raster; die Einzelansicht fängt Esc später selbst ab (contracts/ui-contract.md).
  if (event.key === 'Escape' && !event.defaultPrevented) {
    send('flyout.close');
  }
});

send('ready', { hlsVersion: null });
