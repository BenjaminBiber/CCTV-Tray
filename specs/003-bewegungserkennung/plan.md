# Implementation Plan: Bewegungserkennung

**Spec**: [spec.md](spec.md) | **Date**: 2026-12-08

## Summary

Die Erkennung läuft **im Host**, nicht in der WebView. Nur dort läuft sie unabhängig davon, ob das
Flyout sichtbar ist; eine versteckte WebView2 drosselt Timer und Video-Dekodierung. Pro überwachter Kamera:

```text
HlsSegmentFetcher ──TS-Segmente──▶ ffmpeg (stdin → 320×180 Grau, 2 fps → stdout) ──Frames──▶ MotionDetector
      │ über StreamProxy (gleiche Cookies/Whitelist)                                          │
      └─ hält die letzten Segmente für Ereignisbild und Clip (≥ 5 s Vorlauf)                  ▼
                                                     MotionMonitorService ─▶ MotionEventStore (JPEG + MP4 + JSONL)
                                                              │                ▲
                                                              ├─▶ Bridge `motion.state` (Kachel-Markierung)
                                                              └─▶ MotionViewPolicy ─▶ Flyout öffnen / umschalten / zurück
```

Bei offenem Flyout bedient ein kleiner gemeinsamer **Segment-Cache** die Proxy-Anfragen der WebView aus
den Segmenten, die der Fetcher schon geladen hat. Eine überwachte, sichtbare Kamera wird so nicht doppelt
geladen. Das gilt nur, wenn die WebView dieselbe Variante spielt; sonst lädt sie wie bisher selbst.

## Technical Context

- **Segment-Fetcher** (`HlsSegmentFetcher`, Core):
  - Lädt die Playlist über `StreamProxy` (gleiche Cookies, Whitelist und Redirect-Logik wie die Wiedergabe).
  - Bei einer Master-Playlist wählt er die Variante mit der kleinsten `BANDWIDTH` (FR-202).
  - Er fragt die Media-Playlist im Takt `EXT-X-TARGETDURATION/2` ab, lädt neue Segmente genau einmal (Media-Sequence) und liefert sie als `ReadOnlyMemory<byte>` mit Sequenznummer und Dauer.
  - Bei Lücken in der Sequenz meldet er `Discontinuity`.
  - Fragmentiertes MP4 (`#EXT-X-MAP`, z. B. die Referenzkameras mit `.mp4`-Segmenten): Das Init-Segment wird einmal
    geladen und jedem Segment mitgegeben; ein neues Init-Segment gilt als `Discontinuity`. Dekoder und Ereignisbild
    lesen dann `-f mp4` (Init-Segment, danach die Fragmente) statt `-f mpegts`.
  - Fehler laufen über den vorhandenen Backoff von `StreamLifecycle`.
  - Der Parser ist rein und mit Fixture-Playlists getestet.
  - Segment-Cache: `StreamProxy.SegmentCache` beantwortet GET ohne `Range` auf Nicht-Playlist-URLs (nach der Whitelist-Prüfung) mit dem gespeicherten Content-Type; der Fetcher selbst umgeht ihn per `X-Cctv-Bypass-Cache`. Treffer loggt der Handler als `proxy cache hit`.
- **Dekodierung**: ein langlaufender ffmpeg-Prozess pro Kamera, im vorhandenen `JobObject`, Start/Stopp wie `FfmpegProcess`:

  ```text
  ffmpeg -hide_banner -loglevel error -nostats -thread_type slice
         -probesize 100000 -analyzeduration 500000 -f mpegts -i pipe:0 -an
         -vf fps=2,scale=160:90:flags=area,format=gray -f rawvideo pipe:1
  ```

  - Der Fetcher schreibt die Segmente nacheinander nach stdin; jedes 14 400-Byte-Paket auf stdout ist ein Frame.
  - `-thread_type slice` und das kurze Proben sind nötig: Mit Frame-Threading (Standard, ein Thread je Kern) hält
    der Dekoder so viele Frames zurück, wie ein Segment hat, und das Proben wartet beim Start auf ein weiteres
    Segment. Ohne die Optionen lag die Verzögerung vom Segment-Eintreffen bis zum Ereignis bei 2–2,5 s, mit ihnen
    kommen die Frames eines Segments wenige Millisekunden nach dem Schreiben.
  - Dekodiert wird per Prozessor, ohne `-hwaccel`: Bei 320×180 Grau mit 2 fps bringt der Grafikchip kaum etwas, belegte
    aber mit zwei 1080p-Kameras 187 MB je Kamera (Software: 76 MB, 0,17 % CPU auf i7-14700). Entscheidung CCTV-F0002.
  - Bei `Discontinuity` oder Stream-Neustart wird ffmpeg neu gestartet und der Detektor zurückgesetzt.
  - Nach einem Fehler startet die Pipeline mit Backoff (1 s, verdoppelt bis 30 s) neu und setzt nach dem zuletzt
    verarbeiteten Segment fort, damit das Playlist-Fenster nicht erneut analysiert wird. Ein Dekoder, der von
    selbst endet, bricht den Lauf sofort ab.
  - Überwacht werden Kameras mit `enabled` und `motion.enabled`, solange der globale Schalter `motion.enabled` an ist.
  - Ohne ffmpeg (Debug-Build ohne `fetch-ffmpeg`) bleibt die Erkennung aus, mit einer einmaligen Meldung im Log;
    `MotionMonitorService.IsUnavailable` steht für die Meldung im Kameradialog bereit.
- **MotionDetector** (Core, rein, deterministisch):
  - Eingabe: Grau-Frames 320×180.
  - 3×3-Box-Blur, dann Differenz gegen ein laufendes Hintergrundmodell (exponentieller Mittelwert, α = 0,05; in Bewegungsphasen langsamer, α = 0,01).
  - Pixel-Schwelle und Mindestfläche aus der Empfindlichkeit 1–10 (stückweise linear: 1 = Niedrig Δ ≥ 40 / ≥ 3 %, 5 = Standard Δ ≥ 25 / ≥ 0,8 %, 10 = Hoch Δ ≥ 12 / ≥ 0,1 %).
  - Lichtwechsel (> 60 % geändert) wird gegen die Gesamtfläche geprüft; die Mindestfläche gilt für die größte
    8-zusammenhängende Region geänderter Pixel (iterativer Flood-Fill mit wiederverwendeten Puffern), deren
    Bounding Box die Ereignis-Region ist. Verstreutes Rauschen summiert sich so nicht zu einer Meldung.
  - Schneefilter (CCTV-0048): ausgewertet werden alle Regionen ab Mindestfläche (bis 32, nach Größe). Eine Region
    unter 3 % zählt nur, wenn mindestens 20 % ihrer Pixel zu einer passenden Region des Vorbilds gehörten (um 25 %
    vergrößerte Boxen schneiden sich, Flächenverhältnis 1:3–3:1; CCTV-F0004 O1); bei Empfindlichkeit 10 muss diese
    Spur über 3 Bilder reichen (CCTV-F0005 O1). Ab 8 Regionen in einem Bild gilt Niederschlag: 10 s lang gilt eine
    Mindestfläche von wenigstens 0,5 % (CCTV-F0006 O2) – kleinste Objekte werden dann im Schnee übersehen.
    Aufwärm-Hintergrund = Median der letzten bis zu 5 Bilder, danach Hintergrund-Schritt höchstens 1 Grauwert je Bild.
  - Die Maske aus den Ignorier-Zonen wird auf das 320×180-Raster gerundet.
  - Geänderte Empfindlichkeit oder Zonen übernimmt der laufende Detektor ohne Neustart (`Configure`); das
    Hintergrundmodell bleibt. Nur eine neue Adresse startet die Pipeline neu.
  - Ab > 60 % geänderter Fläche gilt das Bild als Lichtwechsel: Modell neu aufbauen, 3 s Sperre.
  - `MotionStarted` nach 2 Frames über der Schwelle, `MotionEnded` nach 5 s darunter.
  - Ausgabe pro Frame: `Active`, `Fraction`, `BoundingBox` (relativ).
  - Aufwärmphase von 3 s nach Start oder Reset.
- **Ereignisbild**: Bei `MotionStarted` dekodiert ein kurzer ffmpeg-Aufruf das Segment, in dem die Bewegung begann (der Fetcher hält die letzten 3 Segmente), an der passenden Stelle zu einem JPEG:
  - volle Auflösung, `-q:v 3`;
  - dazu ein Vorschaubild von 320 px Breite.
  - Es ist das Rohbild ohne Effekte (FR-210).
- **Clip-Aufzeichnung** (CCTV-0049, FR-212): Zu jedem Ereignis entsteht ein Videoclip ohne Neukodierung aus den
  Segmenten, die ohnehin an den Dekoder gehen.
  - Vorlauf: `ClipPlanner` (Core) bekommt in der Pipeline jedes Segment vor dem Dekoder und hält ohne Ereignis so viele,
    dass sie mindestens 5 s vor dem zuletzt analysierten Bild abdecken (nach `#EXTINF`-Dauer, nicht nach Anzahl).
    Abweichung vom Ticket-Wortlaut: Der Puffer sitzt in der Pipeline, nicht im `HlsSegmentFetcher`, weil nur sie die
    Dekoder-Zeit der Analysebilder kennt; der Fetcher hält weiter seine letzten 3 Segmente.
  - Bei `MotionStarted` beginnt der Clip mit dem jüngsten Segment, das spätestens 5 s vor dem auslösenden Bild beginnt
    (bei 2-s-Segmenten also 5–7 s Vorlauf; kurz nach dem Start der Pipeline weniger). Bis `MotionEnded` kommen die
    folgenden Segmente dazu, bis einschließlich des Segments mit dem letzten Bild der Bewegung.
  - Höchstens 60 s: Würde das nächste Segment den Clip länger machen, endet er davor; die Bewegung läuft als Ereignis
    weiter. Eine Diskontinuität oder ein Dekoder-Neustart beendet den Clip mit den Segmenten davor.
  - Gehalten werden nie mehr als 60 s plus ein Segment, der Speicher wächst also höchstens um 60 s × Bitrate der Variante.
  - Remux (`MotionClipWriter`, App): `ffmpeg -f mpegts|mp4 -i pipe:0 -map 0:v:0 -c copy -an -movflags +faststart -f mp4`
    in eine Zwischendatei `….mp4.part`, bei Erfolg umbenannt. Bei fMP4 steht das Init-Segment vor den Fragmenten.
    ffmpeg läuft im `JobObject`, je Kamera höchstens ein Remux zur selben Zeit (Semaphore), Frist 30 s. Ein Remux
    eines 16-s-Clips dauert etwa 50 ms. Schlägt er fehl, bleibt das Ereignis mit Standbild, mit Warnung im Log.
  - Spur (`MotionTrack`): je Analysebild der Bewegung (dazu das Bild davor, das schon zum Beginn zählte) der
    Zeitversatz zum Clipbeginn = Bildnummer × 0,5 s − Dekoder-Zeit des ersten Clip-Segments, und die Bounding Box
    relativ 0–1. Datei `<Kamera>_<HHmmss>.track.json`:
    `{"version":1,"points":[{"offsetMs":6000,"x":0.59,"y":0.28,"width":0.15,"height":0.21}, …]}`.
  - `MotionClipJob` (Core) führt Ereignis-Ende und fertigen Remux zusammen: Ist der Clip vor dem Ende fertig, trägt die
    Endzeile ihn; sonst folgt eine dritte Zeile mit gleicher `id`.
- **MotionEventStore** (Core-Logik, Dateizugriff abstrahiert):
  - Ordner `Bilder\CCTV Tray\Bewegung\` bzw. `<CCTVTRAY_HOME>\Bewegung\`.
  - Index `events.jsonl`: eine Zeile pro Ereignis, das Ende wird als zweite Zeile mit gleicher `id` nachgetragen, ein
    erst danach fertiger Clip als dritte; beim Laden gewinnt die letzte Zeile je `id`.
  - Bilder unter `yyyy-MM-dd\<Kamera>_<HHmmss>.jpg` bzw. `_thumb.jpg`, Clip und Spur daneben als `.mp4` und `.track.json`.
  - Zeilenformat (`MotionEvent`, camelCase, `null`-Felder entfallen):
    `id`, `cameraId`, `cameraName`, `startUtc`, `endUtc?`, `peak`, `imageFile?`, `thumbFile?`, `clipFile?`, `trackFile?`,
    `clipDurationMs?` (Pfade relativ zum Ereignisordner). Zeilen ohne Clip-Felder (vor CCTV-0049) laden unverändert.
  - Aufräumen nach `retentionDays`/`maxStorageMb` beim Start und stündlich, älteste zuerst; Clips und Spuren zählen zur
    Größe und werden mit dem Ereignis gelöscht.
  - Ein kaputter Index wird als `.bak` beiseitegelegt.
- **MotionViewPolicy** (Core, reiner Zustandsautomat mit `TimeProvider`):
  - Eingaben: `MotionStarted/Ended(camera)`, `UserInteraction`, `FlyoutShown/Hidden(byUser)`, `Pinned`, `FullscreenBusy`, Einstellungen.
  - Ausgaben: `ShowFlyoutNoActivate(camera)`, `SwitchToSingle(camera)`, `RestorePrevious`, `HideFlyout`.
  - Regeln nach spec US1/US2:
    - 60 s Bedienpause, 30 s Ruhe;
    - mindestens 5 s Verweildauer vor einem Wechsel zu einer anderen Kamera;
    - 120 s Abklingzeit nach dem automatischen Schließen;
    - „vorheriger Zustand“ heißt Raster/Einzelansicht/Kamera bzw. geschlossen.
- **UI-Anbindung**:
  - Bridge host→web `motion.state` `{ v:1, type, cameraId, active, box }`. Die Kachel bekommt die Klasse `motion` (roter Rahmen, blinkendes OSD-`MOTION`, `prefers-reduced-motion` beachtet).
  - web→host `user.interaction` (gedrosselt, höchstens 1 pro Sekunde) für die Bedienpause.
  - Umschalten über die vorhandene View-Logik (`view-state.js`), neue Ereignisse `motion-select`/`motion-restore`.
- **Flyout ohne Fokus**: `ShowActivated = false` bzw. `SW_SHOWNOACTIVATE`; prüfen, dass `GetForegroundWindow` unverändert bleibt (SC-204).
- **Vollbild-Sperre**: `SHQueryUserNotificationState`. Bei `QUNS_BUSY`, `QUNS_RUNNING_D3D_FULL_SCREEN`, `QUNS_PRESENTATION_MODE` oder `QUNS_QUIET_TIME` wird nicht geöffnet.
- **Standby**: vorhandene `PowerEvents`. Bei Suspend alle Monitore stoppen, nach Resume neu starten.

## Settings (`settings.json`, schemaVersion bleibt 2)

```json
"motion": {
  "enabled": true, "autoOpen": true, "autoSwitch": true,
  "quietSeconds": 30, "interactionGraceSeconds": 60, "reopenCooldownSeconds": 120,
  "retentionDays": 7, "maxStorageMb": 500
},
"cameras": [ { "...": "...", "motion": { "enabled": false, "sensitivity": 5, "ignoreZones": [ { "x": 0.0, "y": 0.0, "width": 0.3, "height": 0.08 } ] } } ]
```

Beide Abschnitte sind optional und haben Standardwerte, daher gibt es keine neue Migration. Dokumentiert in
`specs/001-cctv-tray/contracts/settings.schema.json` und `data-model.md`.

## Project Structure (neu)

```text
src/CctvTray.Core/Motion/
  HlsPlaylistParser.cs, HlsSegment.cs, HlsSegmentFetcher.cs, SegmentCache.cs
  MotionDetector.cs, MotionFrameResult.cs, SensitivityProfile.cs, ZoneMask.cs
  MotionEvent.cs, MotionEventStore.cs, MotionRetention.cs
  ClipPlanner.cs, ClipSegments.cs, MotionClipJob.cs, MotionTrack.cs, MotionTrackPoint.cs, MotionTrackFile.cs
  MotionViewPolicy.cs, MotionViewCommand.cs
src/CctvTray.Core/Settings/MotionSettings.cs, CameraMotionSettings.cs, IgnoreZone.cs
src/CctvTray.App/Motion/
  MotionDecoderProcess.cs, MotionFrameGrabber.cs, MotionClipWriter.cs, MotionMonitorService.cs, FullscreenGuard.cs
src/CctvTray.App/Dialogs/MotionEventsWindow.xaml(.cs) + ViewModel, ZoneEditorWindow.xaml(.cs) + ViewModel
src/CctvTray.App/Web/wwwroot/js/motion.js (+ tests/motion.test.mjs)
tools/make-motion-clips.ps1, tools/verify-motion.ps1
tests/CctvTray.Core.Tests/Motion/*
```

## Prüfclips (für Tests und SC-201)

`tools/make-motion-clips.ps1` erzeugt mit dem gebündelten ffmpeg kurze, synthetische HLS-Clips nach
`artifacts/motion-clips/`. Sie sind nicht im Repo; das Skript ist deterministisch.

- `still-noise`: Standbild mit `noise=alls=12:allf=t`
- `light-ramp`: Standbild mit Helligkeitsrampe
- `moving-box`: Standbild mit bewegtem Rechteck, 3 % Fläche
- `small-box`: bewegtes Rechteck, 1 % Fläche
- `zone-only`: Bewegung nur oben links
- `two-phases`: 10 s Ruhe, 5 s Bewegung, 40 s Ruhe
- `fmp4-box`: wie `moving-box`, aber als fragmentiertes MP4 mit `#EXT-X-MAP`

`--dev-serve-folder` liefert `<clip>/live.m3u8` als simulierten Live-Stream ab dem ersten Abruf aus;
`tools/verify-motion.ps1` prüft damit Ende-zu-Ende bei geschlossenem Flyout, `tools/measure.ps1 -Motion` misst
CPU und Arbeitsspeicher je Kamera (SC-203). Die App läuft mit `System.GC.ConserveMemory = 9`, weil die laufend
geladenen Segmente (~1 MB) sonst den Large Object Heap und damit den Arbeitssatz stark wachsen lassen.

xUnit-Tests für den Detektor nutzen in C# erzeugte Frames, also kein ffmpeg in `dotnet test`. Die Clips
prüfen den Weg über ffmpeg und den Fetcher Ende-zu-Ende: ausgeliefert über einen lokalen Testserver, z. B.
den `StreamHttpServer` aus specs/002 im Debug-Modus `--dev-serve-folder`.

## Constitution Check

- **I**: Markierung im Retro-Stil (OSD `MOTION`); Ereignisbilder sind Rohbilder. ✅
- **II Ressourcen**: Abweichung, siehe Constitution v1.2.1. Im Hintergrund laufen nur Kameras, die der Nutzer ausdrücklich überwacht, mit niedrigster Variante, 2 fps Analyse in 320×180 Grau (Software-Dekodierung, ≤ 80 MB je Kamera) und gemeinsamem Segment-Cache. Der globale Schalter beendet alles. ✅ (nach Amendment)
- **III**: Jede Kamera hat einen eigenen Monitor mit eigener Fehlerbehandlung; Ausfälle erzeugen keine Ereignisse. ✅
- **IV**: Ereignisse bleiben lokal; keine neuen Netzziele. ✅
- **V**: Bilddifferenz statt Objekterkennung; vorhandenes ffmpeg wird wiederverwendet. ✅
