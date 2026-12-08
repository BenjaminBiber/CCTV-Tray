# Eingebundene Drittkomponenten

Alles liegt lokal im Repo; zur Laufzeit wird nichts von einem CDN geladen.

## hls.js

| | |
|---|---|
| Datei | `hls.min.js` |
| Version | 1.7.4 (npm-Tag `latest`) |
| Quelle | https://registry.npmjs.org/hls.js/-/hls.js-1.7.4.tgz → `package/dist/hls.min.js` |
| SHA-256 | `cfc70cc9e9fc63d071919e087670abc760c8fd1bc889b88588026e4d22193bbe` |
| Lizenz | Apache-2.0, siehe `LICENSE-hls.js` |

Prüfen: `Get-FileHash src/CctvTray.App/Web/wwwroot/vendor/hls.min.js -Algorithm SHA256`

## VT323 (Schrift)

| | |
|---|---|
| Datei | `../fonts/VT323-Regular.ttf` |
| Quelle | https://github.com/google/fonts/raw/main/ofl/vt323/VT323-Regular.ttf |
| SHA-256 | `cf4de751ada78ceac033dbe16a687742939995b77bc2a052ae17a4957958594d` |
| Lizenz | SIL Open Font License 1.1, siehe `../fonts/OFL.txt` |

Prüfen: `Get-FileHash src/CctvTray.App/Web/wwwroot/fonts/VT323-Regular.ttf -Algorithm SHA256`
