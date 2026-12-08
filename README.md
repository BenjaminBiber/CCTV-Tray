# CCTV Tray

[![Build](https://github.com/BenjaminBiber/CCTV-Tray/actions/workflows/build.yml/badge.svg)](https://github.com/BenjaminBiber/CCTV-Tray/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/BenjaminBiber/CCTV-Tray)](https://github.com/BenjaminBiber/CCTV-Tray/releases/latest)
[![Lizenz](https://img.shields.io/github/license/BenjaminBiber/CCTV-Tray)](LICENSE)

![CCTV Tray: vier Kanäle im Raster, einer davon ohne Signal](docs/screenshots/hero.png)

> **English summary** – CCTV Tray is a small Windows tray app that turns your HLS webcams into a retro
> surveillance monitor: click the tray icon and a flyout pops up in the bottom-right corner with a grid of
> live feeds, on-screen display, scanlines, CRT curvature and a proper *NO SIGNAL* when a camera drops out.
> Single view, sequencer, snapshots, stream discovery on web pages, global hotkey, autostart and
> auto-update are included. Windows 10/11, .NET 10, MIT licensed.

Ein Klick aufs Tray-Icon, und unten rechts flackert der Wachmann-Monitor auf: Alle Webcams im Raster,
mit Kanalnummer, Uhrzeit und Bildröhren-Charme. Fällt eine Kamera aus, gibt es ehrliches Schneegestöber.

## Features

- **Raster und Einzelansicht** – alle Kameras auf einen Blick, Klick oder Zifferntaste für Vollbild im Flyout.
- **OSD wie im Wachraum** – `CAM 01 LOBBY`, Datum und Uhrzeit, `REC`-Punkt.
- **CRT-Effekte** – Scanlines, Wölbung, Flimmern; Farblook Original, Schwarzweiß oder Phosphor-Grün.
- **NO SIGNAL** – Rauschen statt schwarzem Bild, automatischer Neuversuch.
- **Sequencer** – schaltet in der Einzelansicht reihum durch die Kanäle.
- **Snapshot** – speichert das aktuelle Bild als PNG.
- **Streams erkennen** – Webseite angeben, die App sammelt die HLS-Playlists ein, die die Seite lädt.
- **Sparsam** – nach dem Schließen läuft ein Nachlauf, danach werden Streams gestoppt und die WebView eingefroren.
- **Komfort** – globaler Hotkey, Autostart mit Windows, Anpinnen, Größe ziehen, Auto-Update.

| Raster | Einzelansicht | NO SIGNAL |
|---|---|---|
| ![Raster](docs/screenshots/grid.png) | ![Einzelansicht](docs/screenshots/single.png) | ![NO SIGNAL](docs/screenshots/nosignal.png) |

| Einstellungen | Streams auf einer Webseite erkennen |
|---|---|
| ![Einstellungen](docs/screenshots/settings.png) | ![Streams erkennen](docs/screenshots/discovery.png) |

## Installation

1. Unter [Releases](https://github.com/BenjaminBiber/CCTV-Tray/releases/latest) die Datei `CCTVTray-win-Setup.exe` laden.
2. Ausführen – die App installiert sich ohne Adminrechte und erscheint im Infobereich der Taskleiste.
3. Rechtsklick aufs Icon → **Kameras verwalten…** und die erste Stream-URL (`…/index.m3u8`) eintragen.

Voraussetzungen: Windows 10 oder 11 (x64) mit WebView2-Runtime (bei Windows 11 dabei; der Installer holt sie sonst nach).
Updates kommen automatisch aus GitHub Releases; „Nach Updates suchen“ im Tray-Menü prüft sofort.

## Bedienung

Linksklick aufs Tray-Icon öffnet und schließt das Flyout, Rechtsklick zeigt das Menü
(Kameras, Darstellung, Einstellungen, Autostart, Konfiguration, Updates, Über, Beenden).

| Taste | Im Raster | In der Einzelansicht |
|---|---|---|
| `1`–`9` | Einzelansicht Kanal n | Wechsel zu Kanal n (Sequencer stoppt) |
| `←` / `→` | – | vorheriger / nächster Kanal |
| `Enter` | Einzelansicht Kanal 1 | – |
| `Esc` | Flyout schließen (nicht, wenn angepinnt) | zurück zum Raster |
| `S` | – | Sequencer an/aus |
| `M` | – | Ton an/aus |
| `P` | – | Snapshot |
| `Strg`+`Alt`+`K` (global, änderbar) | Flyout öffnen/schließen | Flyout öffnen/schließen |

## Konfiguration

Alles steht in `%AppData%\CCTV Tray\settings.json` (Logs daneben in `logs\`). Die Datei darf von Hand bearbeitet
werden – Tray-Menü → **Konfiguration öffnen**, danach **Konfiguration neu laden**. Das vollständige Format
beschreibt das JSON-Schema [`settings.schema.json`](specs/001-cctv-tray/contracts/settings.schema.json).

```json
{
  "schemaVersion": 2,
  "cameras": [
    { "id": "6f1d2a3e-0c51-4b0e-9a8e-1f2b3c4d5e01", "name": "LOBBY",
      "streamUrl": "https://example.org/hls/cam1/index.m3u8", "enabled": true }
  ],
  "appearance": { "colorLook": "original", "scanlines": true, "curvature": true },
  "playback": { "graceSeconds": 60, "retrySeconds": 30, "sequencerSeconds": 10 }
}
```

Für Tests lässt sich der Ordner mit der Umgebungsvariable `CCTVTRAY_HOME` umbiegen.

## Build aus dem Quellcode

Benötigt: .NET 10 SDK, Node.js 24 (nur für die JS-Tests), Windows.

```powershell
dotnet build CctvTray.slnx -c Debug
dotnet test CctvTray.slnx
node --test "src/CctvTray.App/Web/tests/*.test.mjs"
dotnet run --project src/CctvTray.App -- --show
```

### Entwicklung: gebündeltes ffmpeg

Für das Senden der eigenen Webcam bringt die App ein LGPL-ffmpeg mit. Die Binärdateien sind nicht
eingecheckt; [`tools/fetch-ffmpeg.ps1`](tools/fetch-ffmpeg.ps1) lädt die gepinnte Version (SHA-256 geprüft)
in einen gemeinsamen Cache unter `%LocalAppData%\CCTVTray-dev\ffmpeg` und kopiert sie nach
`src/CctvTray.App/Tools/ffmpeg/`. Ein Debug-Build läuft auch ohne; **vor einem Release-Build oder
`dotnet publish` muss jeder frische Clone bzw. Worktree das Skript einmal ausführen**, sonst bricht der Build mit
„ffmpeg fehlt – tools/fetch-ffmpeg.ps1 ausführen“ ab.

```powershell
powershell -ExecutionPolicy Bypass -File tools/fetch-ffmpeg.ps1   # oder: pwsh tools/fetch-ffmpeg.ps1
dotnet run --project src/CctvTray.App -- --dev-list-devices        # Webcams und Mikrofone ins Log schreiben
```

Die Screenshots oben erzeugt [`tools/screenshot.ps1`](tools/screenshot.ps1) aus einem Debug-Build – nur mit
CC-lizenzierten Test-Streams der Blender Foundation und einer absichtlich toten URL.

Releases baut GitHub Actions ([`release.yml`](.github/workflows/release.yml)), sobald `<Version>` in
[`Directory.Build.props`](Directory.Build.props) auf `main` steigt. Änderungen stehen im [CHANGELOG](CHANGELOG.md).

## Architektur

```mermaid
flowchart LR
  subgraph Host["CCTVTray.exe (WPF, .NET 10)"]
    Tray[Tray-Icon und Menü] --> Flyout[Flyout-Fenster]
    Dialogs[Dialoge: Kameras, Erkennung, Einstellungen]
    Proxy[Stream-Proxy<br/>HttpClient + Cookies pro Kamera]
    Core[CctvTray.Core<br/>Settings, Lebenszyklus, Platzierung]
    Updates[Velopack-Updates]
  end
  subgraph Web["WebView2: monitor.html"]
    Grid[Raster / Einzelansicht] --> Hls[hls.js]
    Grid --> Fx[OSD + CRT-Effekte]
  end
  Flyout --> Web
  Web <-- "postMessage-Bridge" --> Flyout
  Hls -- "WebResourceRequested" --> Proxy
  Proxy --> Cams[(HLS-Kameras)]
  Updates --> GH[(GitHub Releases)]
  Tray --> Core
```

Der Host hält genau eine WebView2. Alle HLS-Anfragen der Web-Oberfläche laufen über den Proxy im Host,
weil viele Kameras keine CORS-Header senden und Sitzungs-Cookies setzen. Details und Entscheidungen:
[`plan.md`](specs/001-cctv-tray/plan.md) und [`research.md`](specs/001-cctv-tray/research.md).

## Danksagungen

- [hls.js](https://github.com/video-dev/hls.js) für das Abspielen von HLS im Browser.
- [VT323](https://fonts.google.com/specimen/VT323) von Peter Hull für die Terminal-Schrift.
- [H.NotifyIcon](https://github.com/HavenDV/H.NotifyIcon), [Velopack](https://velopack.io),
  [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) und [Serilog](https://serilog.net).
- Der Blender Foundation für *Big Buck Bunny* und *Tears of Steel* (CC BY 3.0), die in den Screenshots laufen,
  sowie [Mux](https://test-streams.mux.dev) und [Unified Streaming](https://demo.unified-streaming.com) für die Test-Streams.

Alle Lizenzen: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). Sicherheitslücken bitte nach [SECURITY.md](SECURITY.md) melden.

## Lizenz

[MIT](LICENSE) © 2026 Benjamin Biber
