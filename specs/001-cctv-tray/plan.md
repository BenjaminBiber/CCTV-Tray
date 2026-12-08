# Implementation Plan: CCTV Tray – Retro-Überwachungsmonitor für HLS-Webcams

**Branch**: `main` (Spec-Verzeichnis `001-cctv-tray`) | **Date**: 2026-12-08 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/001-cctv-tray/spec.md`

## Summary

Eine Windows-Tray-App, die HLS-Webcams in einem Flyout unten rechts als Retro-Überwachungsmonitor
zeigt: dynamisches Raster, Einzelansicht, OSD, CRT-Effekte, NO-SIGNAL-Rauschen, Sequencer,
Snapshot, Auto-Erkennung von Streams auf Webseiten, Autostart, globaler Hotkey und Auto-Update.

**Technischer Ansatz**: Eine .NET-10-WPF-App (Tray, Flyout-Fenster, Dialoge, Win32-Interop) hostet
**eine** WebView2, in der eine lokal gebündelte Web-Oberfläche (HTML/CSS/Canvas + hls.js) Raster,
Videos, OSD und alle Effekte auf der GPU rendert. Weil die Referenz-Streams **keine CORS-Header**
senden und **partitionierte Sitzungs-Cookies** über einen Redirect setzen (gemessen, siehe
[research.md › R1](research.md)), laufen alle HLS-Anfragen über einen Proxy im Host
(`WebResourceRequested` + `HttpClient` mit Cookie-Container pro Kamera). Das löst zugleich das
Tainted-Canvas-Problem bei Snapshots. Die Auto-Erkennung lädt die Seite in einer zweiten,
unsichtbaren InPrivate-WebView und schneidet `.m3u8`-Anfragen mit. Die Auslieferung erfolgt über
Velopack mit Updates aus GitHub Releases.

## Technical Context

**Language/Version**: C# 14 / .NET 10 (`net10.0-windows`, WPF); JavaScript ES2022 (ES-Module, kein Bundler) für die Web-Oberfläche

**Primary Dependencies**: Microsoft.Web.WebView2 · hls.js 1.x (gebündelt) · H.NotifyIcon.Wpf 2.4.x · CommunityToolkit.Mvvm · Microsoft.Extensions.Hosting · Serilog (+ Extensions.Logging, Sinks.File) · Velopack (+ `vpk` CLI in der CI) · Schrift VT323 (OFL, gebündelt)

**Storage**: JSON-Datei `%AppData%\CCTV Tray\settings.json` (Schema: [contracts/settings.schema.json](contracts/settings.schema.json)); Logs `%AppData%\CCTV Tray\logs`; Snapshots `Bilder\CCTV Tray`; Autostart im Registry-Run-Key (HKCU)

**Testing**: xUnit v3 für `CctvTray.Core`; `node --test` (ohne npm-Abhängigkeiten) für die JS-Logikmodule; manuelle End-to-End-Validierung nach [quickstart.md](quickstart.md)

**Target Platform**: Windows 10 22H2+ / Windows 11, x64, Per-Monitor-V2-DPI, Mehrmonitor

**Project Type**: Desktop-App (Tray) mit eingebetteter Web-Oberfläche

**Performance Goals**: Flyout sichtbar < 300 ms; Bild ≤ 3 s nach Neuverbindung; 4 × 1080p@15 fps flüssig bei < 15 % CPU; NO SIGNAL ≤ 10 s nach Ausfall; Recovery ≤ 35 s

**Constraints**: Im Leerlauf (Nachlauf abgelaufen) 0 Video-Bandbreite und < 1 % CPU; < 300 MB RAM gesamt (App + WebView2) im Dauerbetrieb bei geschlossenem Flyout (mit vier offenen Kameras Richtwert ≈ 400 MB); kein offener lokaler Port; keine Telemetrie; keine CDN-Abhängigkeit zur Laufzeit

**Scale/Scope**: 1 Nutzer, bis 9 Kanäle im Raster (bis 32 konfigurierbar); ~6 Fenster/Dialoge (Flyout, Kameras verwalten, Erkennung, Einstellungen, Über, Kamera bearbeiten); ~15 C#-Services, 6 JS-Module

Offene Punkte (NEEDS CLARIFICATION): **keine**. Alle Fragen sind in [research.md](research.md) (R1–R14) entschieden.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Prinzip | Prüfung vor Phase 0 | Prüfung nach Phase 1 (Design) |
|---|---|---|
| **I. Retro-Look mit lesbarem Bild** | ✅ Alle Effekte sind Spec-Pflicht und einzeln abschaltbar (FR-025); Snapshot als Rohbild (FR-041) | ✅ Effekte sind reine CSS-Overlays bzw. -Filter, per `<body>`-Klasse schaltbar (R3); OSD mit Kontur für Lesbarkeit; Snapshot über Canvas ohne Filter (R11) |
| **II. Ressourcen schonen** | ✅ Nachlauf + Stopp ist Spec-Pflicht (FR-014) | ✅ `StreamLifecycle` + `hls.destroy()` + `TrySuspendAsync` (R6); eine WebView für alles (R2); Rauschen nur bei Bedarf und nur bei sichtbarem Flyout (R3); `capLevelToPlayerSize` (R13) |
| **III. Fehlertolerant** | ✅ NO SIGNAL + Retry ist Spec-Pflicht (FR-015) | ✅ Zustandsautomat pro Kachel mit Stall-Watchdog (R7); Proxy antwortet `502` statt zu werfen; globale Exception-Handler + Serilog (R13); Bridge ignoriert unbekannte Nachrichten |
| **IV. Lokal und privat** | ✅ FR-051 | ✅ Proxy-Whitelist nur für Kamera-Hosts (contracts/stream-proxy.md); Erkennung InPrivate, ohne Interaktion; hls.js/Schrift gebündelt; kein Port; Netzwerk sonst nur zu GitHub Releases |
| **V. Einfachheit** | ✅ | ✅ Zwei Projekte + Tests; Logik ohne UI in `CctvTray.Core` bzw. reinen JS-Modulen; keine Bundler-/npm-Toolchain; WebGL-Barrel-Shader bewusst verschoben (R3) |
| **Techn. Rahmen** | ✅ .NET 10, WPF, MVVM, WebView2 + hls.js, Velopack/GitHub, JSON in `%AppData%`, Deutsch/OSD Englisch | ✅ unverändert |

**Ergebnis**: Alle Gates bestanden, keine Abweichungen, *Complexity Tracking* entfällt.

## Project Structure

### Documentation (this feature)

```text
specs/001-cctv-tray/
├── spec.md              # Anforderungen (/speckit-specify)
├── plan.md              # Diese Datei
├── research.md          # Phase 0: Entscheidungen R1–R14
├── data-model.md        # Phase 1: Konfiguration + Laufzeitzustände
├── quickstart.md        # Phase 1: Build, Tests, Validierungsszenarien V1–V20
├── contracts/
│   ├── settings.schema.json   # JSON-Schema der Konfigurationsdatei
│   ├── webview-bridge.md      # Nachrichtenprotokoll Host ↔ WebView
│   ├── stream-proxy.md        # Proxy-URL-Schema + Host-Verhalten
│   └── ui-contract.md         # Tray-Menü, Maus, Tastatur, Kommandozeile, OSD-Texte
├── checklists/
│   └── requirements.md
└── tasks.md             # Phase 2 (/speckit-tasks – noch nicht erstellt)
```

### Source Code (repository root)

```text
CctvTray.slnx
Directory.Build.props               # LangVersion, Nullable, TreatWarningsAsErrors, gemeinsame Versionen
Directory.Packages.props            # Central Package Management

src/
├── CctvTray.Core/                  # net10.0 – keine UI-/Win32-Abhängigkeit, voll unit-getestet
│   ├── Settings/                   # AppSettings, Camera, …, SettingsStore (atomar, .bak), SettingsValidator, Migrations
│   ├── Playback/                   # StreamLifecycle (Running/Grace/Stopped), ProxyUrl, ProxyWhitelist
│   ├── Discovery/                  # PlaylistClassifier (Master/Variante), UrlNormalizer, NameSuggester
│   ├── Placement/                  # FlyoutPlacement (Rechtecke + DPI → Fensterrechteck/Ecke)
│   ├── Input/                      # HotkeyParser
│   └── Snapshots/                  # SnapshotFileName
│
└── CctvTray.App/                   # net10.0-windows, WPF, OutputType WinExe, AssemblyName CCTVTray
    ├── Program.cs                  # VelopackApp.Build().Run(); Single-Instance; Generic Host; App.Run()
    ├── App.xaml(.cs)               # DI-Bootstrap, globale Exception-Handler
    ├── app.manifest                # PerMonitorV2, Windows-10/11-Kompatibilität
    ├── Tray/                       # TrayIconService (H.NotifyIcon), TrayMenu
    ├── Flyout/                     # FlyoutWindow.xaml, FlyoutController (Toggle-Race, Pin, Resize 16:9)
    ├── Web/                        # WebViewHost, StreamProxyHandler, BridgeDispatcher
    │   ├── wwwroot/                # → https://app.cctv.invalid/
    │   │   ├── monitor.html  preview.html
    │   │   ├── css/          crt.css osd.css layout.css
    │   │   ├── js/           main.js grid-layout.js tile-state.js tile.js proxy-url.js noise.js bridge.js sequencer.js
    │   │   │                 hls-setup.js osd-format.js camera-diff.js appearance.js
    │   │   ├── fonts/        VT323-Regular.ttf (+ OFL.txt)
    │   │   └── vendor/       hls.min.js VERSIONS.md LICENSE-hls.js
    │   └── tests/                  # node --test: grid-layout, tile-state, proxy-url, noise, hls-setup, osd-format, camera-diff, appearance
    ├── Discovery/                  # StreamDiscoveryService (unsichtbare InPrivate-WebView2)
    ├── Dialogs/                    # CamerasWindow, CameraEditWindow, DiscoveryWindow, SettingsWindow, AboutWindow (+ ViewModels)
    ├── Platform/                   # Win32-Interop: NotifyIconRect, MonitorInfo, AppBar, HotkeyService, AutostartService, SingleInstance (Mutex+Pipe), PowerEvents
    ├── Updates/                    # UpdateService (Velopack UpdateManager + GithubSource)
    └── Assets/                     # tray.ico (Retro-Kamera, hell/dunkel), app.ico

tests/
└── CctvTray.Core.Tests/            # xUnit v3

.github/workflows/
├── build.yml                       # push/PR: restore, build, dotnet test, node --test
└── release.yml                     # Version gestiegen auf main: publish win-x64 self-contained → vpk pack --framework webview2 → vpk upload github
```

**Structure Decision**: Eine Desktop-App aus zwei Projekten. Alles, was ohne Fenster, WebView oder
Win32 auskommt, liegt in `CctvTray.Core` (Prinzip V, testbar). `CctvTray.App` enthält Views,
Interop und die gebündelte Web-Oberfläche, deren Logikmodule ebenfalls rein und mit `node --test`
testbar sind. Ein separates Web-Projekt oder eine npm-Toolchain ist nicht nötig.

## Architektur-Überblick

```text
 ┌──────────────── CctvTray.App (WPF, .NET 10) ─────────────────────────────────────────────┐
 │ TrayIconService ─► FlyoutController ─► FlyoutWindow ─┐                                   │
 │ HotkeyService ───┘        │                          │ hostet                            │
 │ SingleInstance ───────────┘                          ▼                                   │
 │                     StreamLifecycle (Core)   WebViewHost (WebView2, app.cctv.invalid)    │
 │                           │ start/stop             │  ▲ Bridge (contracts/webview-bridge)│
 │ SettingsStore (Core) ─────┴──── config ───────────►│  │                                  │
 │                                                    ▼  │                                  │
 │                              StreamProxyHandler ◄── WebResourceRequested                 │
 │                               (proxy.cctv.invalid, HttpClient + Cookies pro Kamera)      │
 │ StreamDiscoveryService (2. WebView2, InPrivate) ─► PlaylistClassifier/NameSuggester (Core)│
 │ UpdateService (Velopack/GitHub) · AutostartService (HKCU Run) · PowerEvents · Serilog    │
 └──────────────────────────────────────────────────────────────────────────────────────────┘
            Web-Oberfläche (monitor.html): grid-layout · tile(+hls.js) · tile-state · noise ·
            sequencer · OSD/CRT-CSS · Snapshot-Canvas → postMessage
```

## Umsetzungsreihenfolge (Grundlage für `/speckit-tasks`)

1. **Fundament**: Solution, Central Package Management, Core-Projekt, Testprojekt, CI `build.yml`.
2. **US1 (P1) – MVP**: SettingsStore (lesen), Tray-Icon, FlyoutPlacement + FlyoutController,
   WebViewHost + StreamProxyHandler, `monitor.html` mit Raster, hls.js, OSD, CRT-Overlays,
   Tile-Zustände, Rauschen, StreamLifecycle (Nachlauf).
3. **US2 (P1)**: Einzelansicht, Tastatur, Bildstörungs-Übergang, Ton.
4. **US4 (P2)**: Pin, Resize 16:9, Größe speichern, Mehrmonitor/Taskleistenkanten.
5. **US7 (P2)**: Kontextmenü, Single-Instance, Hotkey, Autostart, Velopack + `release.yml` + UpdateService.
6. **US3 (P2)**: Kameradialog, manuelles Hinzufügen mit Vorschau, Discovery-Service + Dialog, Konfiguration öffnen/neu laden.
7. **US8 (P3)**: Darstellungsmenü (Farb-Looks, Effekt-Schalter).
8. **US5 (P3)**: Sequencer. **US6 (P3)**: Snapshot.
9. **Härtung**: Standby/Netzwerk-Resume, Stall-Watchdog-Feinschliff, Dauertest SC-006, Quickstart V1–V20.

## Risiken

| Risiko | Auswirkung | Gegenmaßnahme |
|---|---|---|
| `WebResourceRequested`-Proxy limitiert den Durchsatz bei 9 × 1080p | Ruckeln | Messen in V20; Antwort-Body als Stream (nicht puffern); Fallback: `capLevelToPlayerSize` + Höchstzahl gleichzeitiger 1080p-Streams |
| Ein Kamera-Server ändert sein Session-Verfahren (z. B. Token im JS) | Kamera bleibt NO SIGNAL | Erkennung erneut ausführen; Proxy hält Cookies pro Kamera; Grund wird im Dialog angezeigt |
| Tray-Icon im Überlaufbereich → kein Icon-Rechteck | falscher Monitor | Fallback auf den Monitor der Hauptaufgabenleiste (R4) |
| H.NotifyIcon ist auf .NET 10 nur als Preview offiziell ausgewiesen | Build- oder Laufzeitprobleme | Kapselung in `TrayIconService`; Ausweichen auf `System.Windows.Forms.NotifyIcon` |
| GitHub-Repo bzw. öffentliche Releases existieren noch nicht | keine Updates | Einrichtung als eigener Task vor dem ersten Release; der Repo-Owner ist ein Platzhalter in `UpdateService` |

## Complexity Tracking

Keine Verstöße gegen die Constitution, daher keine Einträge.
