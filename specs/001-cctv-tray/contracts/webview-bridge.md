# Contract: Host ↔ WebView Bridge (v1)

Transport: `CoreWebView2.PostWebMessageAsJson` (Host → Web) und
`window.chrome.webview.postMessage(obj)` (Web → Host). Jede Nachricht ist ein JSON-Objekt mit
`v: 1` und `type`. Unbekannte `type`-Werte werden geloggt und ignoriert, nie mit einer Exception
beantwortet. Der Host verarbeitet nur Nachrichten mit `Source` `https://app.cctv.invalid/…` (R14).

Die Payload-Felder stehen flach neben `v` und `type`, etwa
`{"type":"tile.state","v":1,"channel":2,"cameraId":"…","state":"live"}`. Nachrichten mit anderem
`v`, ohne `type` oder mit ungültigen Feldern werden wie unbekannte geloggt und ignoriert.
Umsetzung: Nachrichten-Records und `BridgeProtocol` in `CctvTray.Core.Bridge`, `BridgeDispatcher`
(App) pro WebView, in JS `send(type, payload)` / `on(type, handler)` aus `js/bridge.js`.

Seite: `https://app.cctv.invalid/monitor.html` (Flyout). Der Discovery-Dialog verwendet
`preview.html` mit einer Teilmenge (`config`, `streams.start`, `streams.stop`, `tile.state`).

## Host → Web

| type | Payload | Wann | Erwartete Wirkung |
|---|---|---|---|
| `config` | `{ cameras:[{channel,id,name,streamUrl}], appearance:{…}, playback:{…} }` | nach `ready`, nach jeder Konfigurationsänderung | Raster neu aufbauen; laufende Streams unveränderter Kameras laufen weiter |
| `streams.start` | `{}` | `StreamLifecycle` → `Running` | Alle Kacheln `idle` → `connecting` |
| `streams.stop` | `{}` | `StreamLifecycle` → `Stopped` | Alle `hls.destroy()`, Kacheln → `idle`, Rauschen aus |
| `visibility` | `{ visible: bool }` | Flyout gezeigt/versteckt | Rausch-/Uhr-Animationen pausieren, wenn unsichtbar; Ton aus bei `false` |
| `pin.state` | `{ pinned: bool }` | nach `ready` und nach jedem `pin.toggle` | Pin-Knopf zeigt den Zustand (`aria-pressed`) |
| `network.resume` | `{}` | Resume aus Standby / Netzwerk wieder da | Sofortiger Retry aller `nosignal`-Kacheln |
| `view.toggle` | `{}` | (reserviert, z. B. Hotkey-Erweiterungen) | — |
| `snapshot.saved` | `{ channel, fileName }` | nach erfolgreichem Schreiben | Blitz + OSD „SNAPSHOT SAVED“ (2 s) |
| `snapshot.failed` | `{ channel, reason }` | Fehler beim Schreiben | OSD „SNAPSHOT FAILED“ (2 s) |
| `motion.state` | `{ cameraId, active: bool, box?: {x,y,width,height} }` | Bewegung beginnt/endet (specs/003, nach `ready` für laufende Bewegungen) | Kachel bekommt bzw. verliert die Klasse `motion` (roter Rahmen, blinkendes OSD `MOTION`) |
| `motion.view` | `{ action: "select"\|"restore", cameraId? }` | `MotionViewPolicy` schaltet um bzw. kehrt nach Ruhe zurück | `select`: vorherige Ansicht merken, Einzelansicht der Kamera; `restore`: gemerkte Ansicht wiederherstellen |

## Web → Host

| type | Payload | Wirkung im Host |
|---|---|---|
| `ready` | `{ hlsVersion }` | sendet `config`; startet ggf. `streams.start` |
| `tile.state` | `{ channel, cameraId, state: "idle"\|"connecting"\|"live"\|"nosignal", reason? }` | Statusanzeige im Kamera-Dialog / Tooltip; `reason` z. B. `"codec"`, `"http 404"`, `"stall"` |
| `snapshot` | `{ channel, cameraId, pngBase64, width, height }` | Größenprüfung (≤ 20 MB), Datei schreiben (R11), Antwort `snapshot.saved`/`failed` |
| `pin.toggle` | `{}` | Pin umschalten (Knopf im Web-Rahmen) |
| `settings.open` | `{}` | Einstellungsdialog öffnen |
| `cameras.manage` | `{}` | Kameradialog öffnen (Leerzustand-Knopf „NO CAMERAS“) |
| `flyout.close` | `{}` | Flyout ausblenden (`Esc` im Raster; das Web entscheidet anhand der Ansicht, der Host ignoriert es bei angepinntem Flyout) |
| `user.interaction` | `{ kind?: "pointer"\|"key"\|"contextmenu" }` | Bedienpause der `MotionViewPolicy` neu starten; das Web sendet höchstens 1 pro Sekunde |
| `log` | `{ level: "debug"\|"info"\|"warn"\|"error", message, stack? }` | in Serilog schreiben (max. 4 KB pro Nachricht, gekürzt) |

## Invarianten

- Das Web sendet nie URLs, die der Host als Navigation ausführen soll. Navigationen außerhalb von
  `app.cctv.invalid` werden in `NavigationStarting` abgebrochen, `NewWindowRequested` wird immer
  abgelehnt.
- `pngBase64` ist das unveränderte Videobild in `videoWidth × videoHeight` (ohne Filter/OSD).
- Die Kanalnummern im Web entsprechen 1:1 dem `channel` aus `config`.
