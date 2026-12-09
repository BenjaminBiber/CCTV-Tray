# Changelog

Alle nennenswerten Änderungen an diesem Projekt stehen in dieser Datei.

Das Format folgt [Keep a Changelog](https://keepachangelog.com/de/1.1.0/),
die Versionsnummern folgen [Semantic Versioning](https://semver.org/lang/de/).

## [Unreleased]

## [0.4.0] - 2026-12-09

### Added

- **Vollbild-Ansicht der Aufnahmen**: Doppelklick oder Enter unter „Bewegungen…“ spielt den Clip eines Ereignisses
  randlos im Vollbild auf dem Monitor des Fensters ab – stumm in Schleife, mit rotem Rahmen um den erkannten Bereich
  und Fortschrittsleiste. ←/→ blättert, Leertaste pausiert, B schaltet den Rahmen, Entf löscht nach Rückfrage,
  S speichert MP4 und JPEG, Esc schließt. Die Liste zeigt ein Clip-Symbol mit Clip-Länge.
- **Videoclip pro Bewegungsereignis**: Zu jedem Ereignis entsteht neben dem Standbild ein MP4 ohne Ton
  (`<Kamera>_<HHmmss>.mp4`) von etwa 5 s vor Beginn bis zum Ende der Bewegung, höchstens 60 s – ohne Neukodierung
  aus den ohnehin geladenen Segmenten, abspielbar auch im Windows Media Player. Dazu kommt die Spur des erkannten
  Bereichs (`.track.json`) für den roten Rahmen in einer späteren Vollbild-Ansicht. Clips zählen zur
  Aufbewahrungsgrenze und werden mit dem Ereignis gelöscht; schlägt ein Clip fehl, bleibt das Ereignis mit Standbild.

### Changed

- **Bewegungserkennung** findet kleinere, entfernte Objekte: Analyse in 320×180 statt 160×90, Empfindlichkeit 10
  verlangt nur noch 0,1 % Bildfläche (bei 1080p etwa 45 × 45 px, bisher 0,2 %); Stufe 5 und darunter unverändert.
  Gezählt wird die größte zusammenhängende geänderte Fläche, damit verstreutes Rauschen (Regen, Schnee,
  Kompressionsartefakte) keine Meldung auslöst.
- **Schneefilter**: Bewegungserkennung meldet bei dichtem Schnee oder Regen tags und nachts keine Flocken mehr.
  Kleine Flecken zählen nur, wenn sie über mehrere Bilder an derselben Stelle überlappen (Stufe 10: 3 Bilder);
  bei erkanntem Niederschlag gilt vorübergehend eine Mindestfläche von 0,5 %.

## [0.3.1] - 2026-12-09

### Fixed

- **Checkboxen** zeigen das Häkchen wieder: Im Retro-Theme war es fast schwarz auf dunklem Grund und damit
  unsichtbar (z. B. „Bewegung erkennen“ im Kameradialog). Neues Häkchen in Phosphor-Grün, dazu Hover-, Fokus-
  und Deaktiviert-Zustand im Retro-Stil.
- **Auswahllisten** (Stream-Dialog, Kamerafilter unter „Bewegungen…“) sind wieder lesbar: helle Schrift auf
  hellgrauem Kasten ersetzt durch dunkle Liste im Retro-Stil.

## [0.3.0] - 2026-12-09

### Added

- **Bewegungserkennung:** Überwachte Kameras laufen im Hintergrund mit; das mitgelieferte ffmpeg dekodiert die
  kleinste angebotene Stream-Variante (höchstens 2 Analysebilder pro Sekunde, per Prozessor) und ein Bildvergleich
  meldet Bewegung. Einschalten je Kamera unter „Kameras verwalten…“ → Abschnitt „Bewegung“ (Standard aus), der
  Haken „Bewegungserkennung“ im Tray-Menü pausiert alle Kameras. Lichtwechsel gelten nicht als Bewegung.
- **Markierung:** Die Kachel bekommt einen roten Rahmen und ein blinkendes `MOTION`, bis 5 s nach Ende der Bewegung.
- **Umschalten und automatisches Öffnen:** Bei offenem Monitor schaltet die Ansicht in die Einzelansicht der
  bewegten Kamera und kehrt nach 30 s Ruhe zurück; bei geschlossenem Monitor öffnet sich das Flyout ohne
  Fokusklau und schließt sich nach 30 s Ruhe wieder. Bei Bedienung durch den Nutzer, Vollbild-Anwendungen und
  „Nicht stören“ wird nur markiert bzw. nicht geöffnet. Beides ist in den Einstellungen abschaltbar.
- **Zonen:** Der Zonen-Editor zeigt ein Standbild der Kamera; darin lassen sich bis zu 8 Ignorier-Zonen aufziehen,
  dazu Empfindlichkeit von 1 bis 10 je Kamera.
- **Verlauf:** Tray-Menü → „Bewegungen…“ listet alle Ereignisse mit Vorschaubild, Kamera, Zeit und Dauer, filterbar
  nach Kamera; Bild öffnen, Kamera anzeigen, alle löschen. Bilder liegen unter `Bilder\CCTV Tray\Bewegung`,
  Ereignisse älter als 7 Tage oder über 500 MB werden automatisch gelöscht.
- **README-Kapitel „Bewegungserkennung“** mit Prüfbildern.

### Changed

- Neue Einstellungsabschnitte für Bewegung sind optional mit Standardwerten; `schemaVersion` bleibt 2,
  vorhandene Konfigurationen funktionieren unverändert.

### Fixed

- Fragmentierte MP4-Segmente (`#EXT-X-MAP`) der Referenzkameras werden für die Analyse korrekt dekodiert.
- Speicherzuwachs und verwaiste ffmpeg-Prozesse bei der Bewegungsanalyse behoben; Dekodierung per Prozessor statt
  Grafikchip senkt den Arbeitsspeicher je Kamera auf rund 75 MB.

## [0.2.0] - 2026-12-08

### Added

- **Eigene Webcam streamen:** Im Tray-Menü öffnet „Meine Kamera streamen…“ einen Dialog, über den die eigene
  Webcam als HLS-Stream im lokalen Netz bereitgestellt wird. Ein gebündeltes ffmpeg (LGPL) kodiert das Bild,
  ein HTTP-Server im Host liefert es mit Zugriffs-Token und Filter auf das lokale Netz aus; Geräte und
  Encoder werden automatisch erkannt, im Tray erscheint ein Live-Hinweis, solange gesendet wird.
- **Material Icons:** Google Material Icons lokal gebündelt statt Emojis in Oberfläche, Menüs und Dialogen.
- **Schließen-Knopf** in der Einzelansicht.
- **Neues Tray-Menü** im Retro-Stil mit Icons.
- **Einzelinstanz je Konfigurationsordner:** Mit `CCTVTRAY_HOME` können mehrere getrennte Instanzen laufen.
- **README** mit Logo, Inhaltsverzeichnis, Streaming-Kapitel und neuen Screenshots.

### Changed

- Das Installationspaket enthält jetzt ffmpeg (`Tools\ffmpeg`) und ist dadurch deutlich größer.
- Die Konfiguration hat `schemaVersion` 2; ältere Dateien werden beim Start automatisch migriert.

### Removed

- Bildstörung beim Umschalten der Kamera in der Einzelansicht (samt Einstellung „Umschalt-Glitch“).

### Fixed

- „Abbrechen“ und Schließen in nicht-modalen Dialogen funktionieren wieder.

## [0.1.1] - 2026-12-08

### Changed

- Update-Test: Release ohne funktionale Änderung, an dem die automatische Aktualisierung von 0.1.0 auf 0.1.1 geprüft wird.

## [0.1.0] - 2026-12-08

Erstes öffentliches Release.

### Added

- **Kameras im Retro-Raster ansehen (US1):** Tray-Icon öffnet ein Flyout unten rechts über der Taskleiste mit dem
  Raster aller Kameras (HLS), OSD mit Kanal, Name, Uhrzeit und blinkendem `● REC`, Scanlines und Vignette.
  Ein Proxy im Host reicht die Streams durch (keine CORS-Header, Sitzungs-Cookies je Kamera).
- **NO SIGNAL und Energiesparen:** Ausgefallene Kameras zeigen Schneerauschen und `NO SIGNAL` mit automatischem
  Neuversuch alle 30 s; Streams pausieren eine Minute nach dem Schließen des Flyouts, die WebView wird eingefroren.
- **Einzelansicht (US2):** Klick auf eine Kachel, Wechsel mit den Pfeiltasten, `Esc` zurück ins Raster,
  Bildstörung beim Umschalten, Ton mit `M`.
- **Kameras verwalten und automatisch erkennen (US3):** Kameraverwaltung mit Vorschau, Sortierung und
  Aktivierungsschalter; „Von Webseite erkennen“ findet HLS-Streams einer Seite ohne Duplikate.
- **Flyout anpinnen, Größe und Position (US4):** Pin hält das Flyout im Vordergrund, Größe (16:9) und
  Pin-Zustand bleiben erhalten; Platzierung berücksichtigt Taskleistenseite, mehrere Monitore und DPI.
- **Sequencer (US5):** `S` schaltet automatisch durch die Kanäle (Intervall einstellbar), Offline-Kanäle werden
  übersprungen.
- **Snapshot (US6):** `P` speichert das aktuelle Bild ohne Effekte als PNG in `Bilder\CCTV Tray`.
- **Tray-Menü, Autostart, Hotkey, Updates (US7):** Globaler Hotkey (Standard `Strg+Alt+K`), Autostart mit Windows,
  Einzelinstanz, Hinweis bei belegtem Hotkey und ungültiger Konfiguration, Auto-Update über GitHub Releases
  (Velopack).
- **Darstellung anpassen (US8):** Farblooks (u. a. Schwarz-Weiß), OSD, Scanlines, Wölbung, Flimmern und
  Umschalt-Glitch einzeln schaltbar.
- **Projekt:** README mit Screenshots, Lizenz, Drittanbieter-Hinweise, Issue-/PR-Vorlagen, Dependabot,
  Sicherheitsrichtlinie.

### Security

- Proxy nur für Hosts der Kameras (GET/HEAD), Prüfung der Bridge-Quelle, Navigationssperre in allen WebViews,
  CSP ohne `unsafe-inline`/`unsafe-eval`, getrennte Cookie-Ablage für Erkennung und Wiedergabe.
