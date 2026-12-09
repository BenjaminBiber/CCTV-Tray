<!--
Sync Impact Report
- Version: 1.2.0 → 1.2.1
- Geändert: Prinzip II, Ausnahme Bewegungserkennung: „Hardware-Dekodierung, wenn verfügbar“ ersetzt durch
  begrenzten Arbeitsspeicher je Kamera (Hardware-Dekodierung belegte ~190 MB je Kamera, Entscheidung CCTV-F0002)
- Vorher 1.2.0: Prinzip II (Hintergrund-Analyse für Kameras mit Bewegungserkennung als ausdrückliche Ausnahme),
  Anlass specs/003-bewegungserkennung
- Vorher 1.1.0: Prinzip IV (eigener Stream im LAN), ffmpeg, Kestrel, Material Icons (specs/002-eigener-stream)
- Templates: keine Änderung nötig
- Offene TODOs: keine
-->

# CCTV Tray Constitution

## Core Principles

### I. Retro-Look mit lesbarem Bild
Die App muss wie eine Überwachungsanlage aus den 80er/90er Jahren wirken (OSD, CRT-Effekte,
Signalverlust-Effekte). Die Effekte dürfen das Videobild nie unkenntlich machen. Jeder Effekt
muss sich einzeln abschalten lassen. Snapshots speichern immer das unveränderte Rohbild.

### II. Ressourcen schonen
Streams laufen nur, wenn sie zu sehen sind, plus einer einstellbaren Nachlaufzeit (Standard 60 s).
Ist das Flyout zu und die Nachlaufzeit vorbei, verbraucht die App keine Netzwerkbandbreite für
Videos und praktisch keine CPU. Effekte werden auf der GPU gerendert (CSS/Canvas/WebGL), nie pro
Pixel auf der CPU.
Ausnahme: Kameras, für die der Nutzer die Bewegungserkennung ausdrücklich einschaltet, werden auch
im Hintergrund gelesen – mit der kleinsten angebotenen Variante, höchstens 2 Analysebildern pro
Sekunde in geringer Auflösung und begrenztem Arbeitsspeicher je Kamera. Ein globaler Schalter
beendet das sofort.

### III. Fehlertolerant gegenüber Streams
Ein defekter, langsamer oder offline gehender Stream bringt weder die App noch andere Kacheln
zum Absturz. Fehlerzustände werden im Bild angezeigt („NO SIGNAL“) statt in Dialogen und
automatisch erneut versucht. Alle unbehandelten Ausnahmen werden geloggt, die App läuft weiter.

### IV. Lokal und privat
Es gibt keine Telemetrie und kein Konto. Konfiguration, Logs und Snapshots bleiben lokal
(`%AppData%\CCTV Tray`, `Bilder\CCTV Tray`). Netzwerkzugriffe gehen nur zu den Kamera-URLs,
die der Nutzer selbst eingetragen hat, zu den Seiten, die er für die Erkennung angibt, und zur
Update-Quelle. Eingebundene Web-Bibliotheken, Schriften und Icons (z. B. hls.js, VT323,
Material Icons) werden mit der App ausgeliefert und nicht zur Laufzeit von einem CDN geladen.
Die App öffnet keinen Netzwerk-Port, mit einer Ausnahme: Solange der Nutzer seine Webcam
ausdrücklich streamt, liefert sie den Stream per HTTP aus, nur an Adressen aus dem lokalen Netz und
nur mit geheimem Token im Pfad. Der Sendezustand ist im Tray-Icon immer sichtbar.

### V. Einfachheit
Es wird nur gebaut, was die Spezifikation verlangt (YAGNI). Die Logik ohne UI (Konfiguration,
Rasterberechnung, Stream-Statusautomat, Positionierung, Erkennung) steckt in testbaren Klassen
ohne UI-Abhängigkeit. Code-Behind gibt es nur für reine View-Belange.

## Technische Rahmenbedingungen

- **Plattform**: Windows 10 22H2+ / Windows 11, x64; Mehrmonitor und DPI-Skalierung (100–200 %) werden unterstützt.
- **Runtime/UI**: .NET 10, WPF, MVVM (CommunityToolkit.Mvvm).
- **Video**: WebView2 (Evergreen-Runtime) mit lokal gebündeltem hls.js; OSD und Effekte als HTML/CSS/Canvas im selben WebView.
- **Tray**: Windows-Notification-Area-Icon mit Kontextmenü; globaler Hotkey über `RegisterHotKey`.
- **Icons**: Google Material Icons als lokal gebündelte Schrift (Apache-2.0), in WebView und WPF.
- **Eigener Stream**: gebündeltes ffmpeg (LGPL-Build, unverändert, als eigener Prozess) für Aufnahme
  und HLS-Kodierung; Kestrel im App-Prozess als HTTP-Server, nur während des Sendens.
- **Auslieferung**: Velopack-Installer mit Auto-Update aus GitHub Releases, gebaut per GitHub Actions.
- **Konfiguration**: JSON unter `%AppData%\CCTV Tray\settings.json`, versioniert (Schema-Version im Dokument).
- **Sprache**: Oberfläche Deutsch; OSD-Texte im Bild Englisch im Retro-Stil (CAM 01, REC, NO SIGNAL).

## Entwicklungsablauf

- Ablauf nach Spec-Kit: specify → clarify → plan → tasks → implement.
- Logik ohne UI bekommt Unit-Tests (xUnit), bevor der Code als fertig gilt.
- Jede Änderung baut und testet in der CI (GitHub Actions), bevor ein Release entsteht.
- Commits folgen Conventional Commits (`feat:`, `fix:`, `chore:` …).

## Governance

Diese Constitution hat Vorrang vor anderen Konventionen im Projekt. Jeder Plan (`plan.md`)
prüft im Abschnitt „Constitution Check“, ob er die Prinzipien I–V einhält. Wer davon abweicht,
muss das dort begründen. Änderungen an der Constitution werden versioniert (SemVer: MAJOR =
Prinzip entfernt oder grundlegend geändert, MINOR = Prinzip oder Abschnitt hinzugefügt,
PATCH = Klarstellung).

**Version**: 1.2.1 | **Ratified**: 2026-12-08 | **Last Amended**: 2026-12-09
