# Research: CCTV Tray

**Feature**: [spec.md](spec.md) | **Plan**: [plan.md](plan.md) | **Datum**: 2026-12-08

Alle Punkte, die im Technical Context offen waren, sind hier entschieden. Jeder Punkt nennt
Entscheidung, Begründung und verworfene Alternativen.

---

## R1 – Streams ohne CORS und mit partitionierten Cookies abspielen

**Befund (gemessen am 2026-12-08)**: `https://hofkamera.weidezaun.net/hls/cam1/index.m3u8` antwortet
zuerst mit `302` → `?cookieCheck=1` und `Set-Cookie: cookieCheck=1; SameSite=None; Partitioned`,
danach mit `200` und `Set-Cookie: hlsSession=<uuid>; Partitioned`. Die Master-Playlist verweist auf
`video1_stream.m3u8?session=<uuid>`. Es gibt **keinen** `Access-Control-Allow-Origin`-Header.
Lädt hls.js die Playlists per XHR aus einer lokalen Seite, blockiert das also die CORS-Prüfung,
und Canvas-Snapshots wären „tainted“.

**Decision**: **Stream-Proxy im .NET-Host über `CoreWebView2.WebResourceRequested`.**
- Die Web-Oberfläche läuft auf dem virtuellen Host `https://app.cctv.invalid/`
  (`SetVirtualHostNameToFolderMapping`).
- hls.js lädt alle Playlists und Segmente über eine umgeschriebene URL auf dem virtuellen Host
  `https://proxy.cctv.invalid/<scheme>/<host[:port]>/<pfad>?<query>`
  (Schema: [contracts/stream-proxy.md](contracts/stream-proxy.md)). Umgeschrieben wird in
  `xhrSetup` von hls.js (`xhr.open('GET', toProxy(url), true)`). Von sich aus würde hls.js
  relative URLs gegen `xhr.responseURL`, also die Proxy-Adresse, auflösen (wurzelrelative Pfade
  `/…` gingen dabei verloren). Deshalb meldet ein abgeleiteter Loader (`originalUrlLoader` in
  `js/hls-setup.js`) die angefragte **Original**-URL als Antwort-URL; relative Pfade werden so
  gegen das Original aufgelöst und erst beim Laden auf den Proxy abgebildet.
- Der Host bearbeitet diese Anfragen mit einem `HttpClient` **pro Kamera**
  (`SocketsHttpHandler`, eigener `CookieContainer`, `AllowAutoRedirect = true`, max. 5 Redirects)
  und gibt Body, Status und `Content-Type` zurück. `proxy.cctv.invalid` ist zwar ein anderer
  Origin als `app.cctv.invalid`, der Proxy setzt aber selbst `Access-Control-Allow-Origin:
  https://app.cctv.invalid` (contracts/stream-proxy.md). Damit gibt es keine CORS-Probleme und
  keine tainted Canvas.
- Die Proxy-Host-Whitelist enthält nur Hosts aus der Kameraliste und die Hosts, auf die deren
  Weiterleitungen bzw. Playlists zeigen (Prinzip IV). Alles andere wird mit `403` beantwortet.

**Rationale**: Es öffnet keinen Port (keine Firewall-Abfrage, keine lokale Angriffsfläche). Die
Cookies werden pro Kamera korrekt gehalten, und Snapshots per Canvas funktionieren. Die
Bandbreite ist bei 4 × ~2,7 Mbit/s für `WebResourceRequested` mit Stream-Antworten unkritisch.

**Alternatives considered**:
- *`--disable-web-security` als Browser-Argument*: Das ist ein Sicherheits-Holzhammer für alle
  Seiten im WebView, auch für die Erkennung fremder Seiten. Partitionierte Cookies blieben trotzdem
  ein Problem. Verworfen.
- *Lokaler Kestrel-Proxy auf 127.0.0.1*: Funktioniert, öffnet aber einen Port, und andere lokale
  Prozesse könnten ihn als offenen Proxy missbrauchen. Verworfen.
- *Playlists direkt per `<video src>` (natives HLS)*: Chromium/Edge spielt HLS nicht nativ ab.
  Verworfen.

---

## R2 – Eine WebView für das ganze Flyout oder eine pro Kachel

**Decision**: **Eine einzige WebView2** füllt das Flyout. Raster, Einzelansicht, OSD, Effekte und
Übergänge sind DOM/CSS/Canvas in `monitor.html`. Pro Kamera gibt es ein `<video>` mit einer eigenen
`Hls`-Instanz.

**Rationale**: Nur ein Renderer-Prozess, GPU-Compositing für alle Effekte, Übergänge zwischen
Raster und Einzelansicht ohne Neuladen (dasselbe `<video>`-Element wird per CSS-Grid umpositioniert,
der Stream läuft weiter, und SC-001 „sofort“ ist erfüllt). Kein WPF-Airspace-Problem, weil gar
nichts WPF-seitig über dem Video liegt.

**Alternatives considered**: Eine WebView pro Kachel kostet mehr Speicher (Prinzip II) und macht
Übergänge schwierig. Verworfen.

---

## R3 – CRT-Effekte, Farb-Looks, Rauschen

**Decision**:
- **Scanlines**: CSS-Overlay `repeating-linear-gradient` (2–3 px Periode, ~15 % Deckkraft,
  `mix-blend-mode: multiply`).
- **Wölbung/Vignette**: abgerundete Ecken (`border-radius` ~4 %) plus `radial-gradient`-Vignette
  und innerer Schatten. Das ist eine *angedeutete* Wölbung, keine echte Barrel-Verzerrung.
- **Flimmern**: CSS-Animation auf der Overlay-Deckkraft (±3 %, ~8 Hz), bei
  `prefers-reduced-motion` aus.
- **Farb-Looks**: CSS-`filter` auf dem `<video>`: Original = keiner; S/W =
  `grayscale(1) contrast(1.1)`; Grünstich = `grayscale(1) sepia(1) hue-rotate(70deg) saturate(2.5) brightness(0.9)`.
- **Schneerauschen**: `<canvas>` in niedriger Auflösung (160×90), Zufallspixel bei ~20 fps,
  per CSS `image-rendering: pixelated` hochskaliert. Ein Generator wird für alle Offline-Kacheln
  geteilt und läuft nur, wenn mindestens eine Kachel Rauschen zeigt und das Flyout sichtbar ist.
- **Bildstörung beim Umschalten**: entfallen (2026-12-08, FR-024).
- **OSD**: Webfont *VT323* (OFL-Lizenz, lokal gebündelt), weiße Schrift mit 1 px schwarzer Kontur.

**Rationale**: Alles läuft im GPU-Compositor und ist einzeln per CSS-Klasse am `<body>` schaltbar
(FR-025). Das 160×90-Rauschen kostet weniger als 1 ms pro Frame.

**Alternatives considered**: Ein *WebGL-Shader mit echter Barrel-Verzerrung* sieht besser aus,
erfordert aber das Kopieren jedes Videoframes in eine Textur und braucht mehr GPU. Als mögliche
Erweiterung notiert, nicht Teil von v1 (Prinzip V).

---

## R4 – Tray-Icon und Flyout-Positionierung

**Decision**:
- **Tray-Icon**: NuGet `H.NotifyIcon.Wpf` (stabil 2.4.x, kompatibel mit `net10.0-windows`).
  Es bietet Linksklick-Events, ein WPF-`ContextMenu` und Benachrichtigungen. Fällt die Bibliothek
  aus, ist der Wechsel auf `System.Windows.Forms.NotifyIcon` lokal in `TrayIconService` gekapselt.
- **Icon-Rechteck**: `Shell_NotifyIconGetRect` (Win32) liefert die Bildschirmkoordinaten des Icons,
  daraus `MonitorFromRect` → `GetMonitorInfo` → Arbeitsfläche (`rcWork`) und Monitorfläche (`rcMonitor`).
  Liegt das Icon im Überlauf-Bereich (Rechteck nicht ermittelbar), wird der Monitor der
  Hauptaufgabenleiste verwendet (`SHAppBarMessage(ABM_GETTASKBARPOS)`).
- **Ecke**: Die Taskleistenkante ergibt sich aus der Differenz `rcMonitor` − `rcWork`
  (unten/oben/links/rechts). Das Flyout verankert sich in der Ecke an dieser Kante auf der Seite
  des Tray-Bereichs, mit 8 px Abstand. Bei automatisch ausgeblendeter Taskleiste ist
  `rcWork == rcMonitor`. Dann wird `ABM_GETTASKBARPOS` benutzt und die Taskleistendicke
  freigehalten.
- **DPI**: App-Manifest `PerMonitorV2`. Die Position wird in **physischen Pixeln** per
  `SetWindowPos` gesetzt (nicht über WPF `Left/Top`), die Größe in DIP × DPI des Zielmonitors.
- Die Berechnung (Eingabe: Rechtecke + DPI, Ausgabe: Fensterrechteck) ist eine reine Funktion
  `FlyoutPlacement.Compute(...)` in `CctvTray.Core` und wird per Unit-Test abgedeckt (SC-007).

**Alternatives considered**: Immer nur `SystemParameters.WorkArea` (Hauptmonitor) zu verwenden,
widerspricht der Klärung „Monitor mit Tray-Icon“. Verworfen.

---

## R5 – Flyout-Verhalten: Fokusverlust, Toggle, Pin

**Decision**:
- `Window.Deactivated` → ausblenden, wenn nicht angepinnt.
- **Toggle-Race**: Ein Klick aufs Tray-Icon deaktiviert zuerst das Flyout (es wird ausgeblendet),
  danach kommt das Klick-Event. Deshalb merkt sich der `FlyoutController` den Zeitpunkt des letzten
  Ausblendens durch Deaktivierung. Ein Tray-Klick innerhalb von 250 ms danach öffnet das Flyout
  *nicht* erneut.
- Pin an → `Topmost = true`, Deaktivierung wird ignoriert. Pin aus → `Topmost = false`
  (Flyout bleibt offen, bis der Fokus wechselt).
- Öffnen: `Show()` + `Activate()` + `SetForegroundWindow`; davor kurz `Topmost = true/false`, damit das
  Fenster auch ohne Vordergrundrecht (Öffnen per Code oder Hotkey) vor anderen Fenstern liegt.
  Esc im Raster meldet das Web als `flyout.close` (contracts/webview-bridge.md). Das Fenster ist rahmenlos
  (`WindowStyle=None`, `ResizeMode=CanResize` mit `WindowChrome` für die Resize-Griffe nur oben,
  links und oben links), `ShowInTaskbar=false` und hat den Stil `WS_EX_TOOLWINDOW` (nicht in Alt+Tab).
- Resize: Das Seitenverhältnis von 16:9 wird in `WM_SIZING` erzwungen. Die rechte bzw. untere
  Kante bleibt verankert.

---

## R6 – Streams pausieren und stoppen (Nachlauf)

**Decision**: Ein Zustandsautomat `StreamLifecycle` in C# (Core) kennt die Zustände
`Stopped → Running → Grace(60 s) → Stopped`.
- Flyout öffnet → `Running`: Der Host sendet `{type:"streams.start"}` an die WebView.
- Flyout schließt → `Grace`: Ein Timer startet. Das `<video>` läuft weiter, aber
  `CoreWebView2Controller.IsVisible=false` spart Compositing.
- Timer läuft ab → `Stopped`: `{type:"streams.stop"}`. JS ruft `hls.destroy()` auf, setzt
  `video.removeAttribute('src')` und `video.load()`, stoppt den Rauschgenerator.
  Anschließend `CoreWebView2.TrySuspendAsync()` (Renderer friert ein, CPU ≈ 0, SC-003).
- Öffnen während `Grace` → zurück zu `Running` ohne Neuverbindung.
- Öffnen in `Stopped` → `Resume()`, dann `streams.start` mit „CONNECTING…“-Rauschen (FR-016).

**Rationale**: Die WebView bleibt erhalten (schnelles Öffnen, SC-001), ist aber eingefroren. Die
geschätzte Speicherbasis von ~120–180 MB liegt unter dem Limit von 300 MB (SC-006).

---

## R7 – Offline- und Stall-Erkennung, Neuversuch

**Decision** (JS-Modul `tile-state.js`, rein und testbar):
- Zustände pro Kachel: `idle → connecting → live → nosignal → (retry) connecting`.
- `live`, sobald `requestVideoFrameCallback` den ersten Frame meldet.
- `nosignal` bei `Hls.Events.ERROR` mit `fatal=true`, beim Verbindungsfehler des Proxys oder wenn
  10 s lang kein neuer Frame kommt (Stall-Watchdog über die Zeitstempel von
  `requestVideoFrameCallback`; FR-015).
- Neuversuch: nach dem Intervall (Standard 30 s) `hls.destroy()` und eine neue Instanz.
  Nicht fatale Netzwerkfehler behandelt hls.js selbst (eigene Retries).
- `navigator.onLine`/`online`-Event und `ResumeFromStandby` (Host meldet `PowerModeChanged`)
  lösen einen sofortigen Neuversuch aller `nosignal`-Kacheln aus.

---

## R8 – Auto-Erkennung von Streams auf Webseiten

**Decision**: `StreamDiscoveryService` mit einer **eigenen, unsichtbaren WebView2** (separates
`CoreWebView2Environment`-Profil `discovery`, InPrivate, damit Cookies nicht in die Wiedergabe
lecken):
- `AddWebResourceRequestedFilter("*", All, CoreWebView2WebResourceRequestSourceKinds.All)`,
  damit auch Anfragen aus iframes erfasst werden.
- Erfasst werden Anfragen, deren URL-Pfad auf `.m3u8` endet, **oder** Antworten
  (`WebResourceResponseReceived`) mit `Content-Type` `application/vnd.apple.mpegurl` bzw.
  `application/x-mpegURL`.
- Laufzeit: bis zu 15 s nach `NavigationCompleted` der Hauptseite, abbrechbar (FR-034). Es gibt
  keine Klicks und keine Skript-Injektionen, die Seiteninhalte verändern. Wurde mindestens eine
  Playlist gefunden und kommt 5 s lang keine neue Adresse hinzu, endet der Mitschnitt vorzeitig.
  Meldet die Seite nach 30 s noch kein `NavigationCompleted`, beginnen die 15 s trotzdem.
  Pop-ups, Downloads, Skript-Dialoge und Berechtigungsanfragen werden abgelehnt, der Ton ist stumm.
- Jede Playlist-Adresse wird einmal mit einem eigenen `HttpClient` (eigene Cookies je Lauf)
  geladen, zuerst ohne Sitzungsparameter. Antworten ohne `#EXTM3U` (z. B. 404 einer gerade nicht
  sendenden Kamera) fallen weg.
- **Deduplizierung** (rein, in Core: `PlaylistClassifier`): Jede gefundene Playlist wird einmal
  geladen. Enthält sie `#EXT-X-STREAM-INF`, ist sie eine Master-Playlist; ihre Varianten werden
  aus der Ergebnisliste entfernt. Query-Parameter wie `session=`, `cookieCheck=`, `token=` werden
  für den Vergleich ignoriert und beim Speichern abgeschnitten, sofern die URL ohne sie gültig ist
  (bei weidezaun: `/hls/camN/index.m3u8`).
- **Namensvorschlag**: (1) Pfadsegment vor der Datei, wenn es nicht generisch ist
  (`cam1` → „Cam1“). (2) Sonst der Seitentitel plus laufende Nummer. Die Namen sind im Dialog
  editierbar.
- Die Vorschau läuft über denselben Proxy-Mechanismus in einer kleinen WebView im Dialog.

**Alternatives considered**: Eine statische Text-Analyse wurde im Interview zugunsten des
Mitschnitts verworfen. Ein Headless-Chromium (Playwright) wäre ein zusätzlicher Browser-Download
von ca. 150 MB. Verworfen.

---

## R9 – Konfiguration

**Decision**: `System.Text.Json` (Source-Generator, `JsonSerializerContext`), Datei
`%AppData%\CCTV Tray\settings.json`, Schema siehe [contracts/settings.schema.json](contracts/settings.schema.json).
- **Atomar speichern**: in `settings.json.tmp` schreiben, dann `File.Replace` mit Backup
  `settings.json.bak`.
- **Ungültige Datei** (Parse- oder Validierungsfehler): Die App überschreibt sie nicht, benutzt die
  zuletzt gültige Konfiguration im Speicher (beim Start die `.bak`, sonst die Standardwerte) und
  meldet das per Tray-Benachrichtigung (FR-035). Solange die Datei ungültig ist, sind Änderungen
  über die Oberfläche gesperrt; die Meldung bietet „Datei öffnen“ an.
- `schemaVersion` (int, aktuell 1); Migrationen als Kette `Migrate_n_to_n+1`.
- Kein `FileSystemWatcher`: Neu geladen wird beim Start und über „Konfiguration neu laden“ (laut Spec).

---

## R10 – Globaler Hotkey, Autostart, Single-Instance, Standby

**Decision**:
- **Hotkey**: `RegisterHotKey` auf einem unsichtbaren Message-Only-Fenster (`HwndSource` mit
  `HWND_MESSAGE`), `MOD_CONTROL|MOD_ALT|MOD_NOREPEAT` + `K`. Schlägt die Registrierung fehl
  (`ERROR_HOTKEY_ALREADY_REGISTERED`), gibt es einmalig eine Tray-Benachrichtigung (FR-043).
  Der Parser für Hotkey-Strings („Ctrl+Alt+K“) liegt in Core und ist getestet.
- **Autostart**: `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, Wert `CCTV Tray` =
  `"<Velopack-Root>\CCTVTray.exe" --autostart`. Der Velopack-Root-Stub hat einen stabilen Pfad,
  der Updates überlebt. `--autostart` heißt: das Flyout nicht öffnen.
- **Single-Instance**: benannter `Mutex` `Local\CCTVTray-{GUID}`. Die zweite Instanz sendet
  `"show"` über eine `NamedPipe` an die erste und beendet sich (FR-007). Ist `CCTVTRAY_HOME`
  gesetzt, bekommen Mutex und Pipe einen Zusatz aus dem Ordnerpfad (Hash), sodass je Ordner eine
  Instanz läuft – nötig für die Ende-zu-Ende-Prüfung des eigenen Streams mit zwei Instanzen.
- **Standby**: `SystemEvents.PowerModeChanged` (Resume) → Neuverbindung aller Kacheln (R7).

---

## R11 – Snapshot als Rohbild

**Decision**: JS zeichnet das aktuelle Frame mit `drawImage(video, 0, 0, video.videoWidth,
video.videoHeight)` auf eine Offscreen-`<canvas>` (ohne CSS-Filter, also das Rohbild), erzeugt
mit `toBlob('image/png')` ein PNG und schickt es Base64-kodiert per `postMessage` an den Host. Der
Host prüft die Größe (max. 20 MB), schreibt die Datei nach `<SnapshotFolder>\<Name>_<Zeitstempel>.png`
(Dateiname in Core bereinigt, ungültige Zeichen → `_`) und bestätigt mit `snapshot.saved`.
Möglich ist das, weil alle Medien über den Proxy mit CORS-Freigabe für `app.cctv.invalid` kommen (R1).

**Alternatives considered**: `CoreWebView2.CapturePreviewAsync` würde Effekte und OSD mit
erfassen und nur die Bildschirmauflösung liefern, widerspricht also der Klärung. Verworfen.

---

## R12 – Auslieferung und Updates

**Decision**: **Velopack** (NuGet `Velopack` in der App, CLI `vpk` in der CI).
- `Program.Main`: `VelopackApp.Build().Run()` als erste Zeile, dann WPF-`App`.
- Build: `dotnet publish -c Release -r win-x64 --self-contained` →
  `vpk pack --packId CCTVTray --packTitle "CCTV Tray" --mainExe CCTVTray.exe --framework webview2 --icon ...`.
  Die WebView2-Runtime wird so bei Bedarf vom Setup nachinstalliert. Bei self-contained Builds
  gibt es **kein** `--framework net…`, laut Velopack-Doku.
- Updates: `UpdateManager(new GithubSource("https://github.com/<owner>/CCTV-Tray", null, prerelease:false))`.
  Geprüft wird beim Start, wenn die letzte Prüfung über 24 h zurückliegt, sowie manuell.
  `DownloadUpdatesAsync` läuft im Hintergrund, dann kommt eine Tray-Benachrichtigung „Neu starten
  und aktualisieren“ → `ApplyUpdatesAndRestart`.
- CI: GitHub Actions `windows-latest`. `build.yml` (Push/PR: build + test) und `release.yml`
  (Push auf `main`, wenn `<Version>` in `Directory.Build.props` noch kein Tag `v<Version>` hat; zusätzlich
  `workflow_dispatch`): publish → `vpk download github` (Delta-Basis) → `vpk pack` → `vpk upload github --publish
  --tag v<Version>`. So entsteht ein Release ohne manuelles Tag; Repo: `https://github.com/BenjaminBiber/CCTV-Tray`
  (öffentlich). Nach jedem Merge nach `main` pusht ein lokaler Git-Hook im Hauptordner automatisch.
- Die Konfiguration liegt in `%AppData%`, außerhalb des Velopack-Installationsordners, und
  übersteht Updates (SC-008).

**Alternatives considered**: MSIX braucht ein Zertifikat, Inno Setup hat kein eingebautes
Delta-Update. Beide wurden im Interview verworfen.

---

## R13 – Logging, Tests, Projektstruktur

**Decision**:
- **Logging**: `Microsoft.Extensions.Logging` + `Serilog.Extensions.Logging` + `Serilog.Sinks.File`
  (`rollOnFileSizeLimit`, 1 MB, `retainedFileCountLimit: 5`) unter `%AppData%\CCTV Tray\logs`.
  Globale Handler: `DispatcherUnhandledException` (handled = true, loggen),
  `TaskScheduler.UnobservedTaskException`, `AppDomain.UnhandledException`. JS-Fehler
  (`window.onerror`) gehen per Bridge-Nachricht `log` an den Host.
- **DI**: `Microsoft.Extensions.Hosting` (Generic Host) für Services und Lebenszyklus.
- **MVVM**: `CommunityToolkit.Mvvm` (Constitution).
- **Tests**: xUnit v3 + `FluentAssertions`-frei (nur xUnit-Asserts, um Lizenzfragen zu vermeiden)
  für `CctvTray.Core`. JS-Logikmodule (`grid-layout.js`, `tile-state.js`, `proxy-url.js`) mit
  `node --test` (Node 24 vorhanden, keine npm-Abhängigkeiten). UI und Integration werden manuell
  nach [quickstart.md](quickstart.md) geprüft.
- **Solution-Format**: `CctvTray.slnx` (.NET-10-SDK, von Rider unterstützt).
- **hls.js**: aktuelle stabile 1.x-Version, als `hls.min.js` unter `Web/wwwroot/vendor/` eingecheckt (mit
  Version in `Web/wwwroot/vendor/VERSIONS.md`, Lizenz Apache-2.0) und nicht vom CDN geladen (Prinzip IV).
  Konfiguration: `lowLatencyMode:false`, `capLevelToPlayerSize:true` (kleinere Varianten im Raster,
  Edge Case 4K), `maxBufferLength:10`, `liveSyncDurationCount:3`; zur Speicherbegrenzung (T080) zusätzlich `backBufferLength:10`, `maxMaxBufferLength:20`, `maxBufferSize:20 MB`, `enableWorker:false`.

---

## R14 – Bridge zwischen Host und WebView

**Decision**: JSON-Nachrichten über `CoreWebView2.PostWebMessageAsJson` und
`window.chrome.webview.postMessage`, jeweils mit `type`-Feld und Versionsfeld `v:1`. Das vollständige
Protokoll steht in [contracts/webview-bridge.md](contracts/webview-bridge.md). Der Host akzeptiert
Nachrichten nur, wenn `e.Source` mit `https://app.cctv.invalid/` beginnt.
`AreDevToolsEnabled` ist nur im Debug-Build aktiv, `AreDefaultContextMenusEnabled=false`,
`IsStatusBarEnabled=false`, `AreBrowserAcceleratorKeysEnabled=false` (außer im Debug-Build).
