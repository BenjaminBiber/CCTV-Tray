# Quickstart & Validierung: Bewegungserkennung

**Feature**: [spec.md](spec.md) | **Plan**: [plan.md](plan.md) | **Ergebnisse**: [checklists/validation.md](checklists/validation.md)

Die Szenarien V29–V40 setzen die Nummerierung aus `specs/002-eigener-stream/quickstart.md` (V21–V28) fort und
decken US1–US4 sowie SC-201–SC-205 ab.

## Voraussetzungen

- Windows 11 x64 (oder Windows 10 22H2), .NET SDK 10.0.x, Node.js ≥ 20 (JS-Tests)
- ffmpeg im Build: `powershell -File tools/fetch-ffmpeg.ps1`, danach `dotnet build CctvTray.slnx -c Debug`
- Prüfclips: `powershell -ExecutionPolicy Bypass -File tools/make-motion-clips.ps1` (die Prüfskripte rufen es
  selbst auf, wenn `artifacts/motion-clips/` fehlt). Die Clips werden nicht committet.
- Die App liefert die Clips selbst aus (`--dev-serve-folder artifacts/motion-clips`): `<clip>/live.m3u8` spielt
  einen Clip einmal als Live-Stream ab dem ersten Abruf, `<clip>/loop.m3u8` wiederholt ihn endlos (Dauertest).
- Keine CCTV-Tray-Instanz desselben Builds läuft; jedes Prüfskript arbeitet mit eigenem `CCTVTRAY_HOME`.
- Für SC-203 (V40, CPU und Speicher) eine echte 1080p/15-fps-Kamera; die Messung schreibt keine Bilder ins Repo.

## Bauen und testen

```powershell
dotnet build CctvTray.slnx -c Debug
dotnet test CctvTray.slnx
node --test "src/CctvTray.App/Web/tests/*.test.mjs"
```

## Prüfskripte

| Skript | Szenarien |
|---|---|
| `tools/verify-motion.ps1` | V29, V30, V31, V33, V34, V38 |
| `tools/verify-motion-zones.ps1` | V36, V37 |
| `tools/verify-motion-list.ps1` | V39 |
| `tools/measure.ps1 -Motion` | V40 (SC-203) |
| `tools/measure.ps1 -Soak` | V40 (Dauertest 30 min) |

Aufruf jeweils `powershell -ExecutionPolicy Bypass -File tools/<skript>.ps1`; Ergebnis PASS/FAIL je Prüfung,
Exit-Code 0 bei Erfolg. Die drei `verify-motion*`-Skripte laufen nacheinander (gleiche Exe, eigene Ports).

Regeln der Ansicht (Umschalten, Rückkehr, Verweildauer, Abklingzeit, Vollbild) prüfen zusätzlich die xUnit-Tests
`MotionViewPolicyTests`, die Rückkehr in die vorherige Ansicht `src/CctvTray.App/Web/tests/motion.test.mjs`.

## Szenarien

### V29 – Bewegung wird erkannt (US1-1, FR-202, FR-203, FR-208, SC-201)

Clips `moving-box` (3 % Bildfläche), `small-box` (1 %), `fmp4-box` (fragmentiertes MP4) und `two-phases` als Kameras
mit Erkennung an, Empfindlichkeit 5, Monitor zu.
**Erwartet**: Je Clip mindestens ein Ereignis; `two-phases` genau eins mit Beginn 10 ± 3 s nach Clipstart und
gesetztem Ende. Zu jedem Ereignis ein JPEG in voller Auflösung (1280×720) ohne Effekte und ein Vorschaubild
(320 px breit).

### V30 – Keine Fehlmeldungen (US3-3, Edge Cases, SC-201)

Clips `still-noise` (Rauschen), `light-ramp` (Helligkeitsrampe), `zone-only` mit Zone oben links und eine
Offline-Kamera.
**Erwartet**: 0 Ereignisse für alle vier. Die Offline-Kamera versucht es mit Backoff erneut.

### V31 – Markierung binnen 3 s (US1-1, FR-204, SC-202)

**Erwartet**: Vom Eintreffen des Segments mit Bewegung bis zum Ereignis ≤ 3 s (Log-Zeitstempel), vom Ereignis bis
zur Markierung der Kachel ≤ 3 s; roter Rahmen und `MOTION` in der Kachel, beides weg 5 s nach Ende der Bewegung.

### V32 – Umschalten im offenen Raster (US1-2, US1-3, US1-4, FR-205)

Raster offen, 60 s keine Bedienung, Bewegung auf einer überwachten Kamera.
**Erwartet**: Einzelansicht dieser Kamera; nach 30 s Ruhe zurück ins Raster bzw. in die vorherige Einzelansicht;
Bewegung auf einer anderen Kamera wechselt frühestens nach 5 s Verweildauer dorthin.

### V33 – Bedienung hat Vorrang (US1-5, US1-6)

Raster offen und angeheftet, Bedienung per `--dev-motion-interact`, Bewegung auf `moving-box`, Ruhe auf `still-noise`.
**Erwartet**: Kachel markiert, kein Umschaltbefehl; Kameras ohne Erkennung werden nie markiert.

### V34 – Monitor springt auf, ohne Fokus zu stehlen (US2-1, US2-2, FR-206, SC-204)

Nur `two-phases`, Monitor zu, „Bei Bewegung Monitor öffnen“ an.
**Erwartet**: Das Flyout öffnet sich in der Einzelansicht; das Vordergrundfenster (`GetForegroundWindow`) ist
vorher und nachher dasselbe; Screenshot `artifacts/motion-marked.png`; 30 s nach Ende der Markierung schließt das
Flyout wieder.

### V35 – Sperren und Schalter (US2-3, US2-4, US2-5, FR-207)

**Erwartet**: Bei Vollbild-Anwendung oder „Nicht stören“ öffnet das Flyout nicht, das Ereignis entsteht trotzdem;
dieselbe Kamera öffnet es innerhalb von 2 min nach dem automatischen Schließen nicht erneut; „Bei Bewegung Monitor
öffnen“ bzw. „Bei Bewegung auf Kamera umschalten“ aus unterdrückt das jeweilige Verhalten.

### V36 – Abschnitt „Bewegung“ im Kameradialog (US3-1, US3-4, FR-201)

**Erwartet**: Neue Kamera: „Bewegung erkennen“ aus, Empfindlichkeit 5, keine Zonen. Bei 5 überwachten Kameras ein
Lasthinweis, Einschalten bleibt möglich. Ohne ffmpeg ist der Abschnitt gesperrt und nennt den Grund.

### V37 – Zonen-Editor (US3-2, US3-3)

Kamera `zone-only` ohne Zonen, nach dem ersten Ereignis Zone oben links aufziehen und speichern.
**Erwartet**: Standbild geladen, Zone in `settings.json` relativ (0–1), Pipeline übernimmt sie ohne Neustart, bis
zum Clipende kein weiteres Ereignis. Offline-Kamera: Meldung „Kein Bild“ mit „Erneut versuchen“; Abbrechen
verwirft Änderungen. Screenshot `artifacts/zone-editor.png`.

### V38 – Globaler Schalter, Standby, Ausfälle (US3-5, FR-211, Edge Cases)

**Erwartet**: Erkennung einer Kamera aus bzw. globaler Schalter aus beendet Pipelines und ffmpeg binnen 3 s;
Standby stoppt alle Pipelines, Resume startet sie neu; ein abgeschossener Dekoder wird erkannt und neu gestartet,
ohne andere Kameras zu unterbrechen; hartes Beenden der App beendet alle ffmpeg über das Job-Objekt; ohne ffmpeg
bleibt die Erkennung mit Log-Hinweis aus.

### V39 – Fenster „Bewegungen…“ (US4-1, US4-2, US4-4, FR-209)

Testordner mit 5 vorbereiteten Ereignissen.
**Erwartet**: 5 Zeilen, neueste zuerst, mit Vorschaubild, Kamera, Zeit und Dauer; Filter nach Kamera; Vorschaubilder
sperren keine Dateien; „Alle löschen“ fragt nach (Nein behält, Ja leert Liste, Index und Bilder); „Schließen“ und
`Esc` schließen. Screenshot `artifacts/motion-list.png`. Doppelklick öffnet das Bild in der Standard-Bildanzeige,
„Kamera anzeigen“ den Monitor auf der Kamera.

### V40 – Ressourcen und Aufräumen (FR-202, FR-209, SC-203, SC-205)

1. `tools/measure.ps1 -Motion` mit 1080p/15-fps-Kameras: je Kamera ≤ 5 % CPU und ≤ 80 MB zusätzlicher
   Arbeitsspeicher, keine Pipeline-Unterbrechung.
2. `tools/measure.ps1 -Soak`: 30 min mit 3 überwachten Prüfclip-Kameras (`moving-box`, `two-phases`, `fmp4-box` als
   Schleife) bei geschlossenem Flyout. Kein Minutenmittel des privaten Arbeitssatzes (App + Dekoder) ab Minute 6
   liegt mehr als 20 % über Minute 5; nach dem Beenden kein ffmpeg aus dem Programmordner übrig.
3. Aufräumen: Ereignisse älter als 7 Tage bzw. über 500 MB werden samt Bildern gelöscht, älteste zuerst, beim Start
   und stündlich (`MotionEventStoreTests`).
