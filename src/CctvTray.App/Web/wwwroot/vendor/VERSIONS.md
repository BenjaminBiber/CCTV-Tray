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

## Material Icons (Schrift)

| | |
|---|---|
| Dateien | `../fonts/MaterialIcons-Regular.ttf`, `../fonts/MaterialIcons-Regular.codepoints` |
| Quelle | https://github.com/google/material-design-icons/raw/master/font/ (Commit `10ecc14790612ca8fd164e3f4ffe9c16fc50d5b7`, geladen 2026-12-08) |
| SHA-256 (TTF) | `ef149f08bdd2ff09a4e2c8573476b7b0f3fbb15b623954ade59899e7175bedda` |
| SHA-256 (codepoints) | `530f25bf7b2d71c8e1da9476d53f9a9bb6b7e187bff69bb7128bb679b8194894` |
| Lizenz | Apache-2.0, siehe `../fonts/LICENSE-MaterialIcons.txt` |

Prüfen: `Get-FileHash src/CctvTray.App/Web/wwwroot/fonts/MaterialIcons-Regular.ttf -Algorithm SHA256`
