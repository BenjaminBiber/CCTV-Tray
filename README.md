<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/logo-dark.png">
    <source media="(prefers-color-scheme: light)" srcset="docs/logo-light.png">
    <img src="docs/logo-light.png" alt="CCTV Tray" width="640">
  </picture>
</p>

<p align="center">
  <a href="https://github.com/BenjaminBiber/CCTV-Tray/actions/workflows/build.yml"><img src="https://github.com/BenjaminBiber/CCTV-Tray/actions/workflows/build.yml/badge.svg" alt="Build"></a>
  <a href="https://github.com/BenjaminBiber/CCTV-Tray/releases/latest"><img src="https://img.shields.io/github/v/release/BenjaminBiber/CCTV-Tray" alt="Release"></a>
  <a href="LICENSE"><img src="https://img.shields.io/github/license/BenjaminBiber/CCTV-Tray" alt="Lizenz"></a>
</p>

Ein Klick aufs Tray-Icon, und unten rechts flackert der Wachmann-Monitor auf: Alle Webcams im Raster,
mit Kanalnummer, Uhrzeit und Bildröhren-Charme. Fällt eine Kamera aus, gibt es ehrliches Schneegestöber.
Und die eigene Webcam lässt sich mit einem Klick ins lokale Netz senden.

> **English summary** – CCTV Tray is a small Windows tray app that turns your HLS webcams into a retro
> surveillance monitor: click the tray icon and a flyout pops up in the bottom-right corner with a grid of
> live feeds, on-screen display, scanlines, CRT curvature and a proper *NO SIGNAL* when a camera drops out.
> Single view, sequencer, snapshots, motion detection, stream discovery on web pages, streaming your own webcam to the LAN,
> global hotkey, autostart and auto-update are included. Windows 10/11, .NET 10, MIT licensed.

![CCTV Tray: vier Kanäle im Raster, einer davon ohne Signal](docs/screenshots/hero.png)

## Inhalt

- [Features](#features)
- [Screenshots](#screenshots)
- [Installation](#installation)
- [Bedienung](#bedienung)
- [Eigene Kamera streamen](#eigene-kamera-streamen)
- [Bewegungserkennung](#bewegungserkennung)
- [Konfiguration](#konfiguration)
- [Entwicklung](#entwicklung)
- [Architektur](#architektur)
- [Lizenz und Drittkomponenten](#lizenz-und-drittkomponenten)

## Features

- **Raster und Einzelansicht** – alle Kameras auf einen Blick, Klick oder Zifferntaste für Vollbild im Flyout.
- **OSD wie im Wachraum** – `CAM 01 LOBBY`, Datum und Uhrzeit, `REC`-Punkt.
- **CRT-Effekte** – Scanlines, Wölbung, Flimmern; Farblook Original, Schwarzweiß oder Phosphor-Grün.
- **NO SIGNAL** – Rauschen statt schwarzem Bild, automatischer Neuversuch.
- **Sequencer** – schaltet in der Einzelansicht reihum durch die Kanäle.
- **Snapshot** – speichert das aktuelle Bild als PNG.
- **Streams erkennen** – Webseite angeben, die App sammelt die HLS-Playlists ein, die die Seite lädt.
- **Eigene Kamera streamen** – die eigene Webcam als HLS-Stream im lokalen Netz bereitstellen, geschützt durch einen geheimen Link.
- **Bewegungserkennung** – überwachte Kameras laufen im Hintergrund mit; bei Bewegung roter Rahmen, `MOTION` im OSD,
  Umschalten auf die Kamera und ein Verlauf mit Vorschaubildern. Empfindlichkeit und Ignorier-Zonen je Kamera.
- **Sparsam** – nach dem Schließen läuft ein Nachlauf, danach werden Streams gestoppt und die WebView eingefroren.
- **Komfort** – globaler Hotkey, Autostart mit Windows, Anpinnen, Größe ziehen, Auto-Update.

## Screenshots

| Raster | Einzelansicht | NO SIGNAL |
|---|---|---|
| ![Raster](docs/screenshots/grid.png) | ![Einzelansicht mit Bedienleiste](docs/screenshots/single.png) | ![NO SIGNAL](docs/screenshots/nosignal.png) |

| Tray-Menü | Eigene Kamera streamen (Testbild) |
|---|---|
| ![Tray-Menü](docs/screenshots/traymenu.png) | ![Stream-Dialog mit Testbild](docs/screenshots/stream.png) |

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
(Monitor, Kameras, eigene Kamera streamen, Bewegungserkennung, Bewegungen, Darstellung, Einstellungen, Autostart, Konfiguration, Updates, Über, Beenden).
In der Einzelansicht blendet eine Mausbewegung die Bedienleiste ein (Anpinnen, Einstellungen, Schließen,
Ton, Sequencer, Snapshot).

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

## Eigene Kamera streamen

CCTV Tray kann die eigene Webcam als HLS-Stream ins lokale Netz senden – andere schauen mit CCTV Tray,
VLC oder einem Browser mit HLS-Unterstützung zu. Alles Nötige (ein LGPL-ffmpeg) bringt der Installer mit.

**Schritte**

1. Rechtsklick aufs Tray-Icon → **Meine Kamera streamen…**
2. Webcam, Mikrofon (Standard: „Kein Ton“ – ein Mikrofon wird nur nach ausdrücklicher Auswahl genutzt) und
   Qualität (480p, 720p oder 1080p bei 15 fps; Standard 720p) wählen.
3. **Senden starten** – nach wenigen Sekunden zeigt die Vorschau das Bild, das Tray-Icon bekommt einen roten
   Punkt und der Tooltip zeigt die Zahl der Zuschauer.
4. **Senden stoppen** im Dialog oder im Tray-Menü beendet die Übertragung; Webcam und Port werden sofort frei.
   Das Schließen des Dialogs allein stoppt nicht.

**Link teilen**

Der Dialog zeigt den Link für Zuschauer in der Form `http://<LAN-IP>:<Port>/live/<Token>/index.m3u8`.
**Link kopieren** (oder im Tray-Menü **Stream-Link kopieren**) legt ihn in die Zwischenablage. In einem
anderen CCTV Tray trägt man ihn unter **Kameras verwalten…** wie jede andere Kamera ein. Hat der Rechner
mehrere Netzwerkkarten, lässt sich die Adresse im Dialog wählen.

**Firewall**

Beim ersten Senden fragt Windows nach einer Freigabe. Damit andere Geräte zuschauen können, die Freigabe für
**private Netzwerke** erteilen. In öffentlichen Netzen (Café, Hotel) blockiert die Firewall den Zugriff in der
Regel – der Dialog weist darauf hin. Der Port (Standard `47110`) ist einstellbar; ist er belegt, bietet der
Dialog den nächsten freien an.

**Sicherheit**

- **Nur LAN** – die App sendet ins lokale Netz, ohne Tunnel ins Internet und ohne Portfreigabe am Router.
  Der Port ist nur geöffnet, solange gesendet wird.
- **Token** – der Link enthält einen zufälligen, geheimen Token (≥ 128 Bit). Ohne gültigen Token antwortet die
  App mit 404; es gibt kein Verzeichnislisting. Der Token bleibt über Neustarts gleich.
- **Neuer Link** – erzeugt einen neuen Token. Der alte Link ist sofort ungültig, Zuschauer mit altem Link
  verlieren das Bild. Das ist der Weg, einen weitergegebenen Link zurückzuziehen.
- Die Übertragung läuft über HTTP ohne Verschlüsselung: Der Token schützt vor zufälligem Zugriff, nicht vor
  Mitlesen im eigenen Netz.

## Bewegungserkennung

CCTV Tray erkennt Bewegung per Bildvergleich – eine Ziege, ein Mensch und ein Auto gelten gleichermaßen als
Bewegung (keine Objekterkennung). Das Dekodieren übernimmt das mitgelieferte ffmpeg.

**Einschalten**

Tray-Menü → **Kameras verwalten…** → Kamera bearbeiten → Abschnitt **Bewegung** → **Bewegung erkennen**
(Standard aus). Überwachte Kameras laufen auch bei geschlossenem Monitor im Hintergrund weiter. Der Haken
**Bewegungserkennung** im Tray-Menü pausiert die Erkennung für alle Kameras auf einmal.

**Empfindlichkeit und Zonen**

- **Empfindlichkeit** 1 (Niedrig) bis 10 (Hoch), Standard 5. Niedriger wählen, wenn Gras, Regen oder Rauschen bei
  Nacht Meldungen auslösen. Gemeldet wird erst, wenn eine **zusammenhängende** Fläche die Mindestgröße erreicht;
  verstreute Einzelpixel (Regen, Schnee, Kompressionsartefakte) zählen nicht zusammen. Ungefähre Mindestgröße
  eines bewegten Objekts:

  | Empfindlichkeit | Mindestfläche | bei 1080p etwa |
  |---|---|---|
  | 1 | 3 % | 250 × 250 px |
  | 5 (Standard) | 0,8 % | 130 × 130 px |
  | 8 | 0,38 % | 90 × 90 px |
  | 10 | 0,1 % | 45 × 45 px |

- **Tipp für entfernte Objekte** (z. B. Tiere im Hintergrund einer Weide): Empfindlichkeit 9–10 wählen und alles,
  was sich ständig bewegt – flatternde Planen, Äste, Wasser, die eingeblendete Uhrzeit –, mit Zonen ausblenden.
  Regentropfen auf der Linse können auf Stufe 10 trotzdem Meldungen auslösen.
- **Schnee und Regen**: Fallende Flocken lösen keine Meldung aus, weil ein Fleck erst zählt, wenn er über mehrere
  Bilder an derselben Stelle bleibt. Bei dichtem Niederschlag gilt vorübergehend eine Mindestfläche von 0,5 %
  (bei 1080p etwa 100 × 100 px); kleinere Objekte werden dann erst nach dem Schnee wieder erkannt.
- **Zonen bearbeiten…** zeigt ein aktuelles Standbild der Kamera. Darin bis zu 8 Rechtecke aufziehen, in denen keine
  Bewegung gemeldet wird – etwa die eingeblendete Uhrzeit, Baumkronen oder eine Straße. Ecken ziehen ändert die
  Größe, `Entf` löscht die gewählte Zone.
- Lichtwechsel (Wolke, Tag/Nacht, Infrarot-Umschaltung) gilt nicht als Bewegung; gemeldet wird erst, wenn sich in
  zwei aufeinanderfolgenden Analysebildern etwas bewegt.

![Zonen-Editor mit einer Ignorier-Zone (Prüfclip)](docs/screenshots/motion-zones.png)

**Was bei Bewegung passiert**

- Die Kachel bekommt einen roten Rahmen und ein blinkendes `MOTION`, bis 5 s nach Ende der Bewegung.
- **Monitor offen:** Die Ansicht schaltet in die Einzelansicht der Kamera und kehrt nach 30 s ohne Bewegung zurück.
  Hat man in den letzten 60 s selbst geklickt oder getippt, wird nur markiert. Bewegt sich eine andere überwachte
  Kamera, wechselt die Ansicht nach mindestens 5 s dorthin.
- **Monitor zu:** Das Flyout öffnet sich in der Einzelansicht, ohne dem aktiven Fenster den Fokus zu nehmen, und
  schließt sich nach 30 s Ruhe wieder – außer man hat es bedient oder angepinnt. Bei Vollbild-Anwendungen und
  „Nicht stören“ bleibt es zu; dieselbe Kamera öffnet es frühestens 2 min nach dem letzten automatischen Schließen
  erneut.
- Beides lässt sich unter **Einstellungen** abschalten: „Bei Bewegung Monitor öffnen“ und
  „Bei Bewegung auf Kamera umschalten“.

**Verlauf**

Tray-Menü → **Bewegungen…** listet alle Ereignisse, neueste zuerst, mit Vorschaubild, Kamera, Zeit, Dauer und – falls
vorhanden – Clip-Symbol mit Clip-Länge, filterbar nach Kamera. Zu jedem Ereignis entsteht ein Videoclip (MP4 ohne Ton,
etwa 5 s vor Beginn bis zum Ende der Bewegung, höchstens 60 s) samt Spur des erkannten Bereichs.

Doppelklick oder Enter öffnet die **Vollbild-Ansicht** auf dem Monitor des Fensters: Der Clip läuft stumm in Schleife
(ohne Clip das Standbild), ein roter Rahmen folgt dem erkannten Bereich, eine schmale Leiste unten zeigt die Position
(Klick springt dorthin); der Mauszeiger verschwindet nach 2 s. Tasten:

| Taste | Wirkung |
|---|---|
| ← / → | vorheriges / nächstes Ereignis (Reihenfolge und Filter der Liste) |
| Leertaste | Pause / Weiter |
| B | Rahmen an/aus (gilt bis zum Beenden der App) |
| Entf | Ereignis nach Rückfrage löschen (Clip, Spur, Bilder), danach das nächste |
| S | Speichern: MP4 und JPEG mit gleichem Namen an einem Ort nach Wahl |
| Esc | schließen |

**Ordner öffnen** zeigt den Ereignisordner, **Kamera anzeigen** öffnet den Monitor auf dieser Kamera, **Alle löschen** leert den Verlauf nach Rückfrage. Die
Bilder liegen unter `Bilder\CCTV Tray\Bewegung`; Ereignisse älter als 7 Tage oder über 500 MB löscht die App beim
Start und stündlich (beides in den Einstellungen änderbar).

![Fenster „Bewegungen“ (Prüfbilder)](docs/screenshots/motion-list.png)

**Ressourcen**

Jede überwachte Kamera lädt dauerhaft die kleinste angebotene Stream-Variante und dekodiert sie per Prozessor mit
höchstens 2 Analysebildern pro Sekunde. Gemessen (Analyse in 320×180): etwa 0,3 % CPU und rund 75 MB Arbeitsspeicher je 1080p-Kamera
(i7-14700). Die Netzlast entspricht dem Stream selbst, auch bei geschlossenem Monitor. Ab 5 überwachten Kameras
weist der Kameradialog auf die höhere Last hin.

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
  "playback": { "graceSeconds": 60, "retrySeconds": 30, "sequencerSeconds": 10 },
  "stream": { "quality": "720p", "port": 47110 }
}
```

Für Tests lässt sich der Ordner mit der Umgebungsvariable `CCTVTRAY_HOME` umbiegen.

## Entwicklung

Benötigt: .NET 10 SDK, Node.js 24 (nur für die JS-Tests), Windows.

```powershell
dotnet build CctvTray.slnx -c Debug
dotnet test CctvTray.slnx
node --test "src/CctvTray.App/Web/tests/*.test.mjs"
dotnet run --project src/CctvTray.App -- --show
```

### Gebündeltes ffmpeg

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

### Bilder

- [`tools/screenshot.ps1`](tools/screenshot.ps1) erzeugt die Screenshots aus einem Debug-Build – nur mit
  CC-lizenzierten Test-Streams der Blender Foundation, einer absichtlich toten URL und der synthetischen
  Testquelle von ffmpeg statt einer echten Webcam.
- [`tools/make-logo.ps1`](tools/make-logo.ps1) erzeugt das Logo oben aus dem App-Icon und der Schrift VT323,
  [`tools/make-icons.ps1`](tools/make-icons.ps1) die Icons selbst. Beide Skripte sind deterministisch.

Releases baut GitHub Actions ([`release.yml`](.github/workflows/release.yml)), sobald `<Version>` in
[`Directory.Build.props`](Directory.Build.props) auf `main` steigt. Änderungen stehen im [CHANGELOG](CHANGELOG.md).

## Architektur

```mermaid
flowchart LR
  subgraph Host["CCTVTray.exe (WPF, .NET 10)"]
    Tray[Tray-Icon und Menü] --> Flyout[Flyout-Fenster]
    Dialogs[Dialoge: Kameras, Erkennung, Einstellungen, Stream]
    Proxy[Stream-Proxy<br/>HttpClient + Cookies pro Kamera]
    Core[CctvTray.Core<br/>Settings, Lebenszyklus, Platzierung]
    Sender[Eigener Stream<br/>ffmpeg + HTTP-Server im LAN]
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
  Dialogs --> Sender
  Sender --> Viewers[(Zuschauer im LAN)]
  Updates --> GH[(GitHub Releases)]
  Tray --> Core
```

Der Host hält genau eine WebView2. Alle HLS-Anfragen der Web-Oberfläche laufen über den Proxy im Host,
weil viele Kameras keine CORS-Header senden und Sitzungs-Cookies setzen. Details und Entscheidungen:
[`plan.md`](specs/001-cctv-tray/plan.md), [`research.md`](specs/001-cctv-tray/research.md) und für das
eigene Streaming [`specs/002-eigener-stream/plan.md`](specs/002-eigener-stream/plan.md).

## Lizenz und Drittkomponenten

[MIT](LICENSE) © 2026 Benjamin Biber

Mitgeliefert bzw. verwendet:

- [hls.js](https://github.com/video-dev/hls.js) (Apache 2.0) für das Abspielen von HLS im Browser.
- [VT323](https://fonts.google.com/specimen/VT323) von Peter Hull (SIL Open Font License 1.1) für die Terminal-Schrift.
- [Material Icons](https://fonts.google.com/icons) von Google (Apache 2.0) für die Symbole.
- [FFmpeg](https://ffmpeg.org/) als LGPL-Build (LGPL v3, ohne GPL- und nonfree-Teile) für das Senden der eigenen Webcam.
- [H.NotifyIcon](https://github.com/HavenDV/H.NotifyIcon), [Velopack](https://velopack.io),
  [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) und [Serilog](https://serilog.net).
- Der Blender Foundation für *Big Buck Bunny* und *Tears of Steel* (CC BY 3.0), die in den Screenshots laufen,
  sowie [Mux](https://test-streams.mux.dev) und [Unified Streaming](https://demo.unified-streaming.com) für die Test-Streams.

Alle Lizenztexte: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). Sicherheitslücken bitte nach [SECURITY.md](SECURITY.md) melden.
