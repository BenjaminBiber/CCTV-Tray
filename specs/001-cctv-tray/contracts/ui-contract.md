# Contract: Bedienung (Tray, Flyout, Tastatur, Kommandozeile)

## Tray-Icon

| Aktion | Wirkung |
|---|---|
| Linksklick | Flyout öffnen/schließen (Toggle; 250-ms-Schutz gegen Deaktivierungs-Race, R5) |
| Rechtsklick | Kontextmenü (unten) |
| Tooltip | `CCTV Tray – n Kameras (m live)`; während des Sendens `CCTV Tray – Sendet (n Zuschauer)` |
| Icon | folgt dem Taskleisten-Theme (`tray-light.ico` / `tray-dark.ico`); während des Sendens (Zustand `Live`) die Variante mit rotem Punkt unten rechts (`tray-light-live.ico` / `tray-dark-live.ico`), spätestens 15 s nach einer Änderung der Zuschauerzahl aktuell, nach Stopp oder Fehler sofort wieder normal |
| Benachrichtigung | bei Zustand `Failed` (Encoder ausgefallen, Kamera abgezogen) mit dem Grund; „Stream-Link kopieren“ bestätigt mit dem Link |

### Kontextmenü (Reihenfolge, deutsch, Icon)

1. **Monitor öffnen** (fett, Standardaktion) – `videocam`
2. ─────
3. **Kameras verwalten…** – `video_settings`
4. **Meine Kamera streamen…** (Dialog unten) – `cast` (`videocam` ist schon „Monitor öffnen“)
   Nur während des Sendens (Zustand `Live`) ersetzen zwei Einträge diesen: **Senden stoppen** (fett) – `stop_circle` und
   **Stream-Link kopieren** (legt `http://<LAN-IP>:<Port>/live/<Token>/index.m3u8` in die Zwischenablage) – `link`.
5. **Darstellung** ▸ – `palette`; darin Farb-Look ▸ (●) Original / ( ) Schwarz-Weiß / ( ) Grünstich (Phosphor); ☑ OSD; ☑ Scanlines; ☑ Wölbung & Vignette; ☑ Flimmern
   ☑ **Bewegungserkennung** (globaler Schalter `motion.enabled`, specs/003 FR-207) – `directions_run`
   **Bewegungen…** (Fenster unten, specs/003 FR-209) – `history`
6. **Einstellungen…** (Nachlauf, Neuversuch, Sequencer-Intervall, Hotkey, Snapshot-Ordner, ☑ „Bei Bewegung Monitor öffnen“, ☑ „Bei Bewegung auf Kamera umschalten“) – `settings`
7. ☐ **Autostart mit Windows** – `rocket_launch`
8. ─────
9. **Konfiguration öffnen** (öffnet `settings.json` mit dem Standard-Editor) – `folder_open`
10. **Konfiguration neu laden** – `refresh`
11. **Nach Updates suchen** – `system_update`
12. **Über CCTV Tray** (Version, Lizenzen: hls.js Apache-2.0, VT323 OFL) – `info`
13. ─────
14. **Beenden** – `power_settings_new`

### Fenster „Bewegungen…“ (specs/003 US4, FR-209)

Einzelfenster im Retro-Theme (`MotionEventsWindow`), nicht modal; „Schließen“ und Escape schließen es.

- Oben: Filter **Kamera** („Alle Kameras“ und jede Kamera mit Ereignissen) und Anzahl („3 Ereignisse“).
- Liste (virtualisiert), neueste zuerst: Vorschaubild (asynchron geladen, Datei wird nicht gesperrt), Kamera,
  Zeit (Ortszeit `dd.MM.yyyy HH:mm:ss`), Dauer (`12 s`, `3 min 05 s`, `1 h 02 min`, ohne Ende `läuft`).
  Neue und abgeschlossene Ereignisse erscheinen live. Spalte **Clip**: Material Icon `movie` (U+E02C) und Clip-Länge
  `m:ss`, leer ohne Clip.
- Doppelklick oder Enter öffnet die Vollbild-Ansicht (unten).
- Unten: **Kamera anzeigen** (Monitor in der Einzelansicht der gewählten Kamera), **Ordner öffnen** (Ereignisordner),
  **Alle löschen** (Rückfrage Ja/Nein, löscht Index und Bilder), **Schließen**.

### Vollbild-Ansicht einer Aufnahme (specs/003 US5, FR-213)

`MotionViewerWindow`: randlos, oberste Ebene, ganzer Monitor des Fensters „Bewegungen…“ (physische Pixel, DPI-korrekt),
schwarzer Hintergrund, Bild seitenrichtig eingepasst.

- Clip per `MediaElement`, stumm, in Schleife; ohne Clip (oder nicht abspielbar) das Standbild.
- Roter Rahmen aus `.track.json` zur Abspielposition: zwischen Punkten ≤ 1 s Abstand interpoliert, sonst nächster Punkt
  innerhalb ±0,5 s; ohne Spur kein Rahmen.
- Oben links Kamera (Großbuchstaben) und Zeit; oben rechts `PAUSED` bei Pause.
- Unten Fortschrittsleiste (10 px), Klick springt an die Stelle. Mauszeiger nach 2 s ohne Bewegung ausgeblendet.
- Tasten: ←/→ vorheriges/nächstes Ereignis in Reihenfolge und Filter der Liste (kein Umbruch), Leertaste Pause/Weiter,
  B Rahmen an/aus (Sitzung, Standard an), Entf Rückfrage `EREIGNIS LÖSCHEN?` mit **Löschen**/**Abbrechen**
  (J/Enter bzw. N/Esc) – löscht Index-Eintrag, Clip, Spur und Bilder, danach nächstes Ereignis, sonst schließen;
  S Speichern-Dialog (Vorschlag `<Kamera>_<yyyy-MM-dd_HH-mm-ss>`) legt `.mp4` und `.jpg` mit gleichem Namensstamm ab;
  Esc schließt.

### Kameradialog, Abschnitt „Bewegung“ (specs/003 US3, FR-201)

Unter der Vorschau im Dialog „Kamera hinzufügen/bearbeiten“ (Überschrift `BEWEGUNG`):

- ☐ **Bewegung erkennen** (Standard aus).
- Regler **Empfindlichkeit** 1–10 mit den Enden „Niedrig“ und „Hoch“, Standard 5.
- **Zonen bearbeiten…** öffnet den Zonen-Editor; daneben die Zonenzahl („Keine Zonen“, „1 Zone“, „3 Zonen“).
- Hinweis zur Last, sobald mit dieser Kamera mehr als 4 Kameras überwacht würden.
- Fehlt ffmpeg, ist der Abschnitt gesperrt und ein Hinweis nennt den Grund.
- Gespeichert wird mit „Speichern“ im Dialog und danach in „Kameras verwalten“; eine laufende Erkennung übernimmt
  Empfindlichkeit und Zonen ohne Neustart (nur eine neue Adresse startet sie neu).

### Zonen-Editor (specs/003 US3)

Modales Fenster `ZoneEditorWindow` im Retro-Theme, Überschrift `IGNORIER-ZONEN`:

- Zeigt ein aktuelles Standbild der Kamera (aus der laufenden Erkennung oder ein frisch geladenes Segment), beim Laden
  `LOADING…`; ohne Bild eine Fehlermeldung mit **Erneut versuchen**.
- Rechteck mit der linken Maustaste aufziehen (höchstens 8 Zonen, Mindestgröße 2 % je Achse), Fläche ziehen
  verschiebt, Ecken ziehen ändern die Größe; alles bleibt im Bild.
- **Entf** oder Kontextmenü **Zone löschen** entfernt die gewählte Zone.
- Zonen halbtransparent grün mit Beschriftung `ZONE n`, die gewählte durchgezogen mit Ziehgriffen.
- **Übernehmen** gibt die Zonen (relativ 0–1) an den Kameradialog zurück; **Abbrechen**/Escape verwirft sie.

### Dialog „Meine Kamera streamen…“ (spec 002 FR-101, FR-102, FR-107)

Einzelfenster im Retro-Theme (`StreamWindow`), nicht modal; Schließen, „Schließen“ und Escape beenden das Senden **nicht**.

- Oben: **Webcam** (DirectShow-Geräte), **Mikrofon** (erster Eintrag und Vorauswahl „Kein Ton“), **Qualität** 480p / 720p (Standard) / 1080p,
  **Adresse** nur bei mehr als einer LAN-Adresse. Geräte werden beim Öffnen asynchron geladen („Suche Kameras und Mikrofone…“).
  Jede Änderung wird sofort im Abschnitt `stream` gespeichert; während des Sendens ist die Auswahl gesperrt.
- Vorschau des eigenen Bildes (WebView mit `preview.html` auf `http://127.0.0.1:<port>/live/<token>/index.m3u8`), nur während des Sendens.
- Link-Zeile: schreibgeschütztes Feld mit `http://<LAN-IP>:<Port>/live/<Token>/index.m3u8`, **Link kopieren**, **Neuer Link**
  (Rückfrage; danach liefert der alte Link sofort 404, auch während des Sendens).
- Hinweiszeilen: Firewall-Satz (nur solange noch nie gesendet wurde), „Keine Kamera gefunden“ (Start deaktiviert),
  „ffmpeg fehlt unter …“, „Kein H.264-Encoder verfügbar.“, „Port n ist belegt. Port m ist frei.“ mit Knopf **Freien Port verwenden**,
  Fehler von ffmpeg (z. B. Gerät belegt).
- Unten: **Senden starten** / **Startet…** / **Senden stoppen** / **Stoppt…** und **Schließen**.
- Debug-Build: `CCTVTray.exe --dev-stream-dialog` öffnet den Dialog, `--dev-stream-testsrc` sendet ein Testbild statt der Webcam.

Aufbau (Stil in `Themes/Retro.xaml`, gilt für das Menü und alle Untermenüs):

- Rahmen: dunkler Hintergrund, 1 px Akzentrand (Phosphor-Grün), Schlagschatten; Schrift Consolas 13 wie die Dialoge.
- Eintrag in vier Spalten: Icon (Material Icons, dieselbe TTF wie `wwwroot/fonts`, als WPF-Resource, Zeichen per
  Codepoint aus `MaterialIcons-Regular.codepoints`) · Text · Tastenkürzel · Pfeil `chevron_right` bei Untermenüs.
- Abhakbare Einträge zeigen `check` in der Icon-Spalte; hat der Eintrag ein Icon (Autostart), steht das Häkchen rechts.
  Die Farb-Looks sind eine Auswahlgruppe und zeigen beim gewählten Look einen Punkt `fiber_manual_record`.
- Hover/Tastaturfokus: Akzent-Hintergrund gedimmt, Text in Akzentfarbe; deaktivierte Einträge gedimmt; Trennlinien in Randfarbe.
- Untermenüs öffnen per Maus (Hover/Klick) und Tastatur (Pfeil rechts/Enter, Pfeil links schließt).
- Debug-Build: `CCTVTray.exe --dev-traymenu <ordner>` speichert Menü und Untermenüs bei 100 % und 200 % als PNG.

## Flyout – Maus

| Element / Geste | Raster | Einzelansicht |
|---|---|---|
| Klick auf Kachel | → Einzelansicht dieses Kanals | — |
| Doppelklick | — | → Raster |
| Rechtsklick auf Kachel | Menü: Einzelansicht, Snapshot | Menü: Snapshot, Ton an/aus, Sequencer an/aus, Zurück zum Raster |
| Pin-Knopf (Icon `push_pin`, oben rechts im Rahmen; angeheftet grün hervorgehoben) | Pin an/aus | Pin an/aus |
| Einstellungen (Icon `settings`, oben rechts) | Einstellungen | Einstellungen |
| Schließen (Icon `close`, oben rechts) | ausgeblendet | → Raster (wie `Esc`) |
| Ton (Icon `volume_off`/`volume_up` je nach Zustand) / SEQ / Snapshot (Icon `photo_camera`), unten rechts | ausgeblendet | Ton / Sequencer / Snapshot |
| Ziehen an oberer/linker Kante bzw. oberer linker Ecke | Größe ändern (16:9) | Größe ändern (16:9) |

Die Knöpfe blenden sich nach 3 s ohne Mausbewegung aus und erscheinen bei Bewegung wieder (FR-026).

### Bewegung (specs/003 FR-204–FR-206)

- Kachel mit Bewegung: Klasse `motion` → roter Rahmen und `MOTION` im OSD unten rechts, blinkend 1 Hz
  (bei `prefers-reduced-motion` ohne Blinken); verschwindet mit `motion.state active:false` (5 s nach Ende der Bewegung).
- Offener Monitor, 60 s ohne Klick/Taste/Kontextmenü: Einzelansicht der Kamera; nach 30 s Ruhe zurück zur vorherigen Ansicht.
  Eine andere Kamera übernimmt erst nach ≥ 5 s Verweildauer. Bedienung beendet die automatische Ansicht.
- Geschlossener Monitor: öffnet ohne Fokuswechsel in der Einzelansicht und schließt nach 30 s Ruhe, sofern nicht bedient
  oder angeheftet; danach 120 s Abklingzeit je Kamera. Nicht bei Vollbild, Präsentation oder „Nicht stören“.
- Debug: `--dev-motion-busy` (Vollbild simulieren), `--dev-motion-interact` (Bedienung simulieren, an die laufende Instanz weitergeleitet).

Icons im Rahmen: Google Material Icons, lokal gebündelt (`wwwroot/fonts/MaterialIcons-Regular.ttf`), als `<span class="material-icons">name</span>`; keine Emojis.

## Flyout – Tastatur (wenn das Flyout den Fokus hat)

| Taste | Raster | Einzelansicht |
|---|---|---|
| `1`–`9` | Einzelansicht Kanal n | Wechsel zu Kanal n (Sequencer stoppt) |
| `←` / `→` | — | vorheriger/nächster Kanal (Sequencer stoppt) |
| `Enter` | Einzelansicht Kanal 1 | — |
| `Esc` | Flyout schließen, nur wenn nicht angepinnt | → Raster |
| `S` | — | Sequencer an/aus |
| `M` | — | Ton an/aus |
| `P` | — | Snapshot |

## Global

| Eingabe | Wirkung |
|---|---|
| Hotkey (Standard `Strg+Alt+K`) | Flyout öffnen/schließen; öffnet auf dem Monitor mit dem Tray-Icon |

## Kommandozeile

| Aufruf | Wirkung |
|---|---|
| `CCTVTray.exe` | Start im Tray; wenn bereits laufend → Flyout der laufenden Instanz öffnen |
| `CCTVTray.exe --autostart` | Start im Tray ohne Flyout (vom Run-Key verwendet) |
| `CCTVTray.exe --show` | wie ohne Argument, öffnet aber auch beim Erststart das Flyout |
| Velopack-Hooks (`--veloapp-*`) | werden von `VelopackApp.Build().Run()` vor allem anderen verarbeitet |

## OSD-Texte (englisch, Großbuchstaben)

`CAM 01 <NAME>` · `08.12.2026 14:03:27` · `● REC` · `CONNECTING…` · `NO SIGNAL` · `NO CAMERA` ·
`NO CAMERAS` · `SEQ` · `SNAPSHOT SAVED` · `SNAPSHOT FAILED` · `AUDIO ON` · `MOTION`
