# Implementation Plan: Eigene Webcam im lokalen Netz streamen

**Spec**: [spec.md](spec.md) | **Date**: 2026-12-08

## Summary

CCTV Tray erzeugt aus einer Webcam einen HLS-Live-Stream und stellt ihn per HTTP im LAN bereit. Ein
gebündeltes **ffmpeg** (LGPL-Build) liest die Webcam über DirectShow, kodiert H.264 (Hardware-
bzw. Media-Foundation-Encoder) und schreibt eine rollierende HLS-Playlist in einen temporären Ordner.
Ein **Kestrel**-Server im App-Prozess liefert diese Dateien nur unter `/live/<Token>/` aus, nur an
Adressen aus dem lokalen Netz, und zählt die Zuschauer. Bedient wird das über einen Dialog
„Meine Kamera streamen…“ und das Tray-Icon.

## Technical Context

- **Encoder**: `ffmpeg.exe` aus den BtbN-Builds (`win64-lgpl-shared`, Release-Linie n9.1).
  Ausgeliefert unter `src/CctvTray.App/Tools/ffmpeg/` (nicht im Git, siehe unten); daneben
  `LICENSE-ffmpeg.txt` (LGPL v3, weil BtbN mit `--enable-version3` baut) und `VERSIONS.md` mit URL und SHA-256.
  - Im Repo liegt nur `tools/fetch-ffmpeg.ps1`. Das Skript lädt die gepinnte Version, prüft den
    SHA-256-Wert und entpackt nur `ffmpeg.exe` (bzw. bei einem `-shared`-Build die nötigen DLLs).
    Es nutzt einen gemeinsamen Cache (`%LocalAppData%\CCTVTray-dev\ffmpeg\<sha>`), damit frische Worktrees nicht
    neu laden. `build.yml` und `release.yml` führen es vor dem Build aus (mit `actions/cache`). Ein MSBuild-Target
    bricht `dotnet publish` bzw. Release-Builds ohne `Tools/ffmpeg/ffmpeg.exe` mit Hinweis auf das Skript ab;
    Debug-Builds laufen auch ohne ffmpeg (der Stream-Dialog meldet dann „ffmpeg fehlt“).
  - Wahl zwischen statischem und `-shared`-Build: der mit der kleineren Gesamtgröße der nötigen
    Dateien. Ergebnis in `VERSIONS.md`.
- **Geräte auflisten**: `ffmpeg -hide_banner -list_devices true -f dshow -i dummy` und Parsen von stderr
  (Video- und Audio-Geräte, Anzeigename plus „Alternative name“). Der Parser liegt in Core und hat Tests mit echten
  Beispielausgaben als Fixtures.
- **Encoder-Wahl**: beim ersten Start einer Sitzung `ffmpeg -hide_banner -encoders` lesen und den ersten
  verfügbaren aus `h264_nvenc`, `h264_qsv`, `h264_amf`, `h264_mf`, `libopenh264` per 1-s-Probe
  (`-f lavfi -i testsrc2=size=320x240:rate=15 -t 1 -f null -`) prüfen; das Ergebnis wird pro App-Lauf gecacht.
  Gibt es keinen, meldet der Dialog „Kein H.264-Encoder verfügbar“.
- **ffmpeg-Aufruf** (Beispiel 720p, ohne Ton):

  ```text
  ffmpeg -hide_banner -loglevel warning -nostats
    -f dshow -rtbufsize 64M -video_size 1280x720 -framerate 15 -i video=<Gerät>
    -vf scale=-2:720,format=yuv420p,fps=15
    -c:v <encoder> -b:v 2500k -maxrate 2500k -bufsize 5000k -g 30 -keyint_min 30 [encoderspezifisch, siehe unten]
    -an
    -f hls -hls_time 2 -hls_list_size 6
    -hls_flags delete_segments+omit_endlist+independent_segments+temp_file
    -hls_segment_filename <dir>\seg_%05d.ts <dir>\index.m3u8
  ```

  - Kein `-nostdin`, weil der Stopp `q` auf stdin schreibt; `-nostats` hält Fortschrittszeilen aus dem Log.
  - Encoderspezifisch: `h264_nvenc` `-preset p4 -tune ll -bf 0`, `h264_qsv` `-preset veryfast -bf 0`,
    `h264_amf` `-usage lowlatency -bf 0`, `h264_mf` `-rate_control cbr -scenario live_streaming`,
    `libopenh264` `-allow_skip_frames 1`.
  - Mit Mikrofon: `-i video=<Gerät>:audio=<Mikrofon>` und `-c:a aac -b:a 96k -ar 48000`.
  - Qualitäten: 480p (854×480, 1000k), 720p (1280×720, 2500k), 1080p (1920×1080, 4500k), jeweils 15 fps.
  - Scheitert das Öffnen mit `-video_size`/`-framerate` (ffmpeg endet vor dem ersten Segment), folgt ein zweiter
    Versuch ohne beide Optionen (Skalierung übernimmt `-vf`). Läuft ffmpeg, liefert aber nach 10 s kein Segment, gilt der
    Start ohne zweiten Versuch als gescheitert.
  - Gerätenamen mit Sonderzeichen werden für die Argumentliste korrekt maskiert (`ProcessStartInfo.ArgumentList`).
- **Testquelle**: Debug-Argument `--dev-stream-testsrc` ersetzt die dshow-Eingabe durch
  `-re -f lavfi -i testsrc2=size=<Größe der Qualität>:rate=15` (plus `-re -f lavfi -i sine=frequency=440:sample_rate=48000`
  und `-map 0:v:0 -map 1:a:0` bei Ton). Damit laufen Tests und Screenshots auf Rechnern ohne Webcam, etwa in der CI.
- **Debug-Argumente** (Debug-Build oder Release mit `CCTVTRAY_DEV=1`): `--dev-stream-testsrc`, `--dev-stream-start`;
  `--dev-stream-start`, `--dev-stream-stop`, `--dev-stream-suspend` und `--dev-exit` leitet eine zweite Instanz über die
  Einzelinstanz-Pipe an die laufende weiter. `tools/verify-stream.ps1` prüft damit Start, Stopp, Fehler, Standby,
  App-Ende und den harten Abbruch; `tools/measure.ps1 -Stream [-VideoDevice <Name>]` misst die CPU von ffmpeg.
- **Zustände** (`StreamSessionState`): `Stopped → Starting → Live → Stopping → Stopped`; `Starting|Live → Failed → Stopped`
  (Failed räumt sofort auf und meldet den Grund); dazu `Starting → Stopping` für Stopp, Standby oder App-Ende vor dem
  ersten Segment. Die Orchestrierung (`StreamSession`) liegt in Core und ist mit einem Encoder-Ersatz getestet; die App
  liefert ffmpeg über die Schnittstelle `IStreamEncoder`.
- **Prozess-Lebensdauer**: ffmpeg läuft in einem Windows-Job-Objekt mit `KILL_ON_JOB_CLOSE`, damit
  es nie verwaist. Zum Stoppen wird `q` auf stdin geschrieben (daher kein `-nostdin`, wenn stdin
  umgeleitet ist; der Pipeline-Manager entscheidet). Nach 2 s folgt `Kill`. stderr landet
  (gekürzt, mit Rate-Limit) im Serilog-Log.
- **Arbeitsordner**: `%LocalAppData%\Temp\CCTVTray-stream\<Sitzungs-GUID>\`, wird beim Stopp und beim
  App-Start (Altlasten) gelöscht.
- **HTTP-Server**: Kestrel über `<FrameworkReference Include="Microsoft.AspNetCore.App" />` im **Core**-Projekt
  (plattformneutral, dadurch mit echten HTTP-Integrationstests prüfbar),
  als eigener `WebApplication`/`IHost`, der nur während des Sendens läuft.
  - Bindung an die gewählte LAN-IPv4 und an `127.0.0.1`, Port aus den Settings (Standard 47110).
  - Routen: `GET|HEAD /live/{token}/index.m3u8` und `GET|HEAD /live/{token}/seg_{n}.ts` (Regex `^seg_\d{5}\.ts$`).
  - Alles andere: 404. Andere Methoden: 405.
  - Token-Vergleich mit `CryptographicOperations.FixedTimeEquals`.
  - Nur Clients aus Loopback, RFC 1918, Link-Local (169.254/16) und IPv6-ULA/-Link-Local; sonst 404.
  - Content-Types: `application/vnd.apple.mpegurl` und `video/mp2t`.
  - Header: `Cache-Control: no-cache` für die Playlist, `Access-Control-Allow-Origin: *` (Wiedergabe in CCTV Tray läuft über den eigenen Proxy, schadet aber nicht).
  - Kein Server-Header, kein Logging von Tokens: im Log steht der Token als `***`.
- **Zuschauerzählung**: `ViewerTracker` in Core zählt die verschiedenen Remote-IP-Adressen, die in den letzten 15 s
  `index.m3u8` abgerufen haben. Die Zeitquelle wird injiziert (`TimeProvider`), damit es testbar ist.
- **Token**: 16 Byte aus `RandomNumberGenerator`, Base64url ohne Padding (22 Zeichen); erzeugt beim ersten Senden
  bzw. bei „Neuer Link“ und in den Settings gespeichert.
- **LAN-Adresse**: `NetworkInterface`s mit Status Up, nicht Loopback/Tunnel, mit IPv4-Gateway; bevorzugt
  Ethernet vor WLAN. Die Auswahl im Dialog, wenn es mehrere gibt. Ein Core-Selektor, testbar über eine abstrakte Interface-Liste.
- **Standby/Ende**: `SystemEvents.PowerModeChanged` (Suspend) und App-Shutdown stoppen die Sitzung (FR-110).
- **Tray**: zusätzliche Icon-Varianten `tray-light-live.ico` und `tray-dark-live.ico` (roter Punkt unten rechts) aus
  `tools/make-icons.ps1`.
  - Tooltip `CCTV Tray – Sendet (n Zuschauer)`.
  - Menü: „Meine Kamera streamen…“ bzw. während des Sendens „Senden stoppen“ (fett) und „Stream-Link kopieren“.

## Settings (`settings.json`, schemaVersion 2)

```json
"stream": {
  "videoDevice": null,
  "audioDevice": null,
  "quality": "720p",
  "port": 47110,
  "token": null,
  "bindAddress": null
}
```

Der Abschnitt ist optional; fehlt er, gelten die Standardwerte (keine eigene Migration nötig).
`schemaVersion` 2 kommt aus dem Fix-Ticket, das `appearance.switchGlitch` entfernt. Die Änderung steht in
`specs/001-cctv-tray/contracts/settings.schema.json` und `data-model.md`.

## Project Structure (neu)

```text
src/CctvTray.Core/Streaming/
  DshowDeviceListParser.cs      # Parsen von -list_devices
  CaptureDevice.cs / CaptureDeviceKind.cs
  StreamQualityProfile.cs       # 480p/720p/1080p → Größe, Bitrate (Enum StreamQuality liegt unter Settings/)
  FfmpegArguments.cs            # baut die Argumentliste (Tests!), FfmpegStreamOptions.cs
  EncoderSelector.cs            # Reihenfolge + Auswahl aus -encoders-Ausgabe
  StreamSession.cs              # Orchestrierung: Ordner, Server, Encoder, Fallback, Fehler (IStreamEncoder.cs)
  StreamSessionTransitions.cs   # erlaubte Zustandswechsel
  LogLineThrottle.cs            # stderr gekürzt und rate-limitiert
  StreamToken.cs                # Erzeugen, Validieren, FixedTimeEquals
  LanAddressSelector.cs         # bevorzugte IPv4
  LanClientFilter.cs            # erlaubte Client-Adressen
  ViewerTracker.cs
  StreamSessionState.cs         # Stopped|Starting|Live|Stopping|Failed
  StreamUrlBuilder.cs           # http://ip:port/live/token/index.m3u8
  StreamHttpServer.cs           # Kestrel, nur während des Sendens
src/CctvTray.Core/Settings/StreamSettings.cs
src/CctvTray.App/Streaming/
  FfmpegLocator.cs, DeviceCatalog.cs, EncoderProbe.cs
  FfmpegProcess.cs (Job-Objekt, stop via q/Kill)
  StreamSessionService.cs (App-Anbindung: Settings, Token, Standby, App-Ende, Ereignisse StateChanged/ViewersChanged)
src/CctvTray.App/Platform/JobObject.cs, DevMode.cs
tools/verify-stream.ps1
src/CctvTray.App/Dialogs/StreamWindow.xaml(.cs) + StreamViewModel.cs
tools/fetch-ffmpeg.ps1
tests/CctvTray.Core.Tests/Streaming/*Tests.cs
```

## Constitution Check

- **I Retro-Look**: Dialog im Retro-Theme; Vorschau zeigt das eigene Bild über denselben HLS-Weg (lokale Adresse) in einer kleinen WebView oder über `StreamPreview`. ✅
- **II Ressourcen**: ffmpeg und Server laufen nur während des Sendens; Hardware- bzw. MF-Encoder; 15 fps. ✅
- **III Fehlertoleranz**: Encoder-Ausfall beendet nur die Sitzung, mit Meldung und Log (FR-109). ✅
- **IV Lokal und privat**: Abweichung begründet, siehe Constitution v1.1.0. Ein Port ist nur während des vom Nutzer gestarteten Sendens offen, nur für das LAN, mit Token. Keine Verbindung ins Internet. ✅ (nach Amendment)
- **V Einfachheit**: ffmpeg statt eigener Media-Foundation-Pipeline; Kestrel statt eigenem HTTP-Parser; keine Web-Player-Seite. ✅

## Lizenz

- ffmpeg (LGPL v3 durch `--enable-version3`; FFmpeg selbst LGPL-2.1 oder später) wird als eigenständiges Programm unverändert mitgeliefert.
- `THIRD-PARTY-NOTICES.md` nennt Version, Quelle, Build-Konfiguration (BtbN, `lgpl`) und den Link zum Quellcode.
- `LICENSE-ffmpeg.txt` liegt neben der exe.
- Der Installer enthält damit kein GPL-Programm.
