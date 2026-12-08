# Changelog

Alle nennenswerten Änderungen an diesem Projekt stehen in dieser Datei.

Das Format folgt [Keep a Changelog](https://keepachangelog.com/de/1.1.0/),
die Versionsnummern folgen [Semantic Versioning](https://semver.org/lang/de/).

## [Unreleased]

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
