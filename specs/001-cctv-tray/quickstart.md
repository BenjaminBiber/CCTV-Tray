# Quickstart & Validierung: CCTV Tray

**Feature**: [spec.md](spec.md) | **Plan**: [plan.md](plan.md)

Diese Anleitung beweist end-to-end, dass die Spezifikation erfüllt ist. Details zu Formaten
stehen in [data-model.md](data-model.md) und [contracts/](contracts/).

## Voraussetzungen

- Windows 11 x64 (oder Windows 10 22H2), WebView2-Runtime (bei Windows 11 vorhanden)
- .NET SDK 10.0.x, Node.js ≥ 20 (nur für die JS-Unit-Tests)
- Internetzugang zu `hofkamera.weidezaun.net` (Referenz-Streams)
- Für den Mehrmonitor-Test: ein zweiter Monitor, idealerweise mit anderer DPI-Skalierung

## Bauen und testen

```powershell
dotnet build CctvTray.slnx -c Debug
```

```powershell
dotnet test CctvTray.slnx
```

```powershell
node --test "src/CctvTray.App/Web/tests/*.test.mjs"
```

Erwartung: alles grün. Die Core-Tests decken `FlyoutPlacement`, `ProxyUrl`, `PlaylistClassifier`,
`UrlNormalizer`, `SettingsStore` (inkl. ungültiger Datei), `HotkeyParser`, `StreamLifecycle` und
`SnapshotFileName` ab, die JS-Tests `grid-layout`, `tile-state`, `proxy-url`, `noise`, `hls-setup`,
`osd-format`, `camera-diff` und `appearance`.

Monitor ohne Flyout prüfen (nur Debug-Build): `CCTVTray.exe --dev-monitor` öffnet `monitor.html` in
einem 1280×720-Fenster, sendet die Kameras aus `settings.json` (Basisordner, ggf. `CCTVTRAY_HOME`)
als `config` plus `streams.start` und loggt jedes `tile.state` mit der Zeit seit dem Start.
Mit `--dev-exit-after=<s>` beendet sich die App nach s Sekunden, `--dev-screenshot=<datei.png>`
speichert vorher einen Screenshot der WebView.

## Starten mit Referenzkonfiguration

1. `%AppData%\CCTV Tray\settings.json` mit dem Beispiel aus
   [contracts/settings.schema.json](contracts/settings.schema.json) (`examples[0]`) anlegen und um
   `cam3`/`cam4` ergänzen.
2. `dotnet run --project src/CctvTray.App`

## Validierungsszenarien

| # | Schritte | Erwartetes Ergebnis | Prüft |
|---|---|---|---|
| V1 | Linksklick aufs Tray-Icon | Flyout unten rechts über der Taskleiste, 2×2-Raster, Live-Bild für alle sendenden Kameras, OSD (`CAM 01 ZIEGEN`, Uhrzeit, blinkendes `● REC`), Scanlines und Vignette | US1, FR-003, FR-011, FR-020–022, SC-001 |
| V2 | In ein anderes Fenster klicken; dann innerhalb von 60 s erneut aufs Icon | Flyout schließt; beim Wiederöffnen ist das Bild **sofort** da (kein CONNECTING) | FR-004, FR-014 |
| V3 | Flyout schließen, 70 s warten; im Task-Manager Netzwerk und CPU von `CCTVTray`/`msedgewebview2` beobachten; dann öffnen | Nach ≈60 s fällt die Bandbreite auf 0 und die CPU < 1 %; beim Öffnen kurz Rauschen + `CONNECTING…`, dann Bild in ≤ 3 s | FR-014, FR-016, SC-001, SC-003 |
| V4 | Kamera mit URL `https://hofkamera.weidezaun.net/hls/cam9/index.m3u8` hinzufügen | Kachel zeigt Schneerauschen + `NO SIGNAL`, App bleibt stabil, Log enthält Neuversuche im 30-s-Takt | FR-015, Prinzip III |
| V5 | WLAN/Netzwerk trennen, 15 s warten, wieder verbinden | Alle Kacheln `NO SIGNAL` innerhalb ≤ 10 s, danach automatisch wieder live (≤ 35 s) | SC-005, Edge Case Netzwerk |
| V6 | Kachel 2 anklicken → `→` → `Esc` | Einzelansicht Kanal 2, dann Kanal 3, dann zurück ins Raster; der Knopf „Schließen“ (oben rechts) führt ebenfalls zurück | US2, FR-012 |
| V7 | Einzelansicht: `M` drücken, dann `Esc` | Ton an (falls Tonspur vorhanden, sonst OSD `AUDIO ON` ohne Ton), nach `Esc` stumm | FR-013 |
| V8 | Einzelansicht: `S` drücken, 25 s warten, dann `1` | Wechsel nach 10 s und 20 s, Offline-Kanäle übersprungen; `1` stoppt den Sequencer | US5, FR-040 |
| V9 | Einzelansicht: `P` drücken | `Bilder\CCTV Tray\Ziegen_<JJJJ-MM-TT_HH-mm-ss>.png` in 1920×1080, **ohne** Scanlines/OSD; Blitz + `SNAPSHOT SAVED` | US6, FR-041 |
| V10 | Pin drücken, in anderes Fenster klicken; Flyout an linker oberer Ecke vergrößern; schließen, App beenden, neu starten, öffnen | Flyout bleibt angepinnt im Vordergrund; Größe 16:9 bleibt nach dem Neustart erhalten, Flyout startet abgepinnt | US4, FR-005, FR-006 |
| V11 | Kameras verwalten → „Von Webseite erkennen“ → `https://hofkamera.weidezaun.net` | Innerhalb von 15 s erscheinen die gerade sendenden Streams `cam1…cam4` (je einmal, ohne `video1_stream.m3u8`-Duplikate) mit Vorschau; bereits eingerichtete sind markiert; Übernahme legt keine Duplikate an | US3, FR-032–034, SC-004 |
| V12 | Erkennung mit `https://example.com` | Meldung „Keine Streams gefunden“ mit Hinweis auf manuelle Eingabe | US3 Szenario 4 |
| V13 | `settings.json` mit Syntaxfehler speichern → Tray → „Konfiguration neu laden“ | Benachrichtigung mit Fehler, Datei bleibt unverändert, Kameras laufen mit letzter gültiger Konfiguration weiter | FR-035 |
| V14 | Darstellung → Schwarz-Weiß; Scanlines aus | Alle Kacheln sofort S/W ohne Scanlines; nach Neustart unverändert | US8, FR-023, FR-025 |
| V15 | `Strg+Alt+K` in einem anderen Programm; zweite Instanz `CCTVTray.exe` starten | Flyout toggelt; zweite Instanz beendet sich und öffnet das Flyout der ersten | FR-043, FR-007 |
| V16 | Hotkey vorher durch ein anderes Tool belegen (z. B. AutoHotkey `^!k::`) und App starten | einmalige Benachrichtigung „Hotkey belegt“, App läuft normal | US7 Szenario 4 |
| V17 | Taskleiste oben anheften bzw. auf 2. Monitor mit 150 % verschieben; Flyout öffnen | Flyout in der Ecke an der Taskleiste nahe dem Tray, vollständig sichtbar, verdeckt die Taskleiste nicht | FR-003, SC-007 |
| V18 | Autostart aktivieren, abmelden/anmelden | Icon im Tray, kein Flyout | FR-042 |
| V19 | Installer aus Release `v0.1.0` installieren, Kameras einrichten, Release `v0.1.1` veröffentlichen, „Nach Updates suchen“ | Benachrichtigung „Neu starten und aktualisieren“ → nach Zustimmung neue Version, Kameras unverändert | FR-044, SC-008 |
| V20 | 4 Kameras im Raster, 10 min laufen lassen | flüssige Wiedergabe, CPU der App-Prozesse < 15 % | SC-002 |

## Dauertest (SC-006)

Die App 7 Tage mit Autostart laufen lassen, inklusive Standby und Netzwerkwechseln. Danach prüfen:
Prozess läuft, Arbeitsspeicher (App + WebView2) < 300 MB, das Log enthält keine `Fatal`-Einträge.
