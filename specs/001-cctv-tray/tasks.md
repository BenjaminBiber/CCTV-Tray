---

description: "Task list for CCTV Tray – Retro-Überwachungsmonitor für HLS-Webcams"
---

# Tasks: CCTV Tray – Retro-Überwachungsmonitor für HLS-Webcams

**Input**: Design documents from `specs/001-cctv-tray/`

**Prerequisites**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md), [data-model.md](data-model.md), [contracts/](contracts/), [quickstart.md](quickstart.md)

**Tests**: Die Constitution verlangt Unit-Tests für alle Logik ohne UI („Logik ohne UI bekommt Unit-Tests, bevor der Code als fertig gilt“). Deshalb gibt es Test-Tasks für `CctvTray.Core` (xUnit v3) und die reinen JS-Module (`node --test`). UI und Integration werden manuell nach [quickstart.md](quickstart.md) geprüft (V1–V20).

**Organization**: Tasks are grouped by user story to enable independent implementation and testing of each story.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (US1–US8 aus spec.md)
- Pfade relativ zum Repository-Root, Struktur laut [plan.md › Project Structure](plan.md)
- Kurzformen: `App/` = `src/CctvTray.App/`, `Core/` = `src/CctvTray.Core/`, `Tests/` = `tests/CctvTray.Core.Tests/`, `wwwroot/` = `src/CctvTray.App/Web/wwwroot/`, `webtests/` = `src/CctvTray.App/Web/tests/`

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Solution, Projekte, Abhängigkeiten, CI

- [x] T001 Create solution `CctvTray.slnx`, `Directory.Build.props` (Nullable enable, LangVersion latest, TreatWarningsAsErrors, ImplicitUsings) and `Directory.Packages.props` (Central Package Management: Microsoft.Web.WebView2, H.NotifyIcon.Wpf 2.4.x, CommunityToolkit.Mvvm, Microsoft.Extensions.Hosting, Serilog.Extensions.Logging, Serilog.Sinks.File, Velopack, xunit.v3, Microsoft.NET.Test.Sdk) in the repository root
- [x] T002 Create class library `src/CctvTray.Core/CctvTray.Core.csproj` (`net10.0`, keine UI-/Windows-Abhängigkeit) and add it to `CctvTray.slnx`
- [x] T003 Create WPF app `src/CctvTray.App/CctvTray.App.csproj` (`net10.0-windows`, `UseWPF`, `OutputType WinExe`, `AssemblyName CCTVTray`, `ApplicationManifest app.manifest`, `Web/wwwroot/**` als Content mit CopyToOutputDirectory, Projekt-Referenz auf Core) plus `src/CctvTray.App/app.manifest` (PerMonitorV2-DPI, supportedOS Windows 10/11)
- [x] T004 [P] Create xUnit v3 test project `tests/CctvTray.Core.Tests/CctvTray.Core.Tests.csproj` referencing Core and add it to `CctvTray.slnx`
- [x] T005 [P] Vendor web assets: latest stable hls.js 1.x `hls.min.js` + `LICENSE-hls.js` + `VERSIONS.md` (Version, Quelle, SHA-256) in `src/CctvTray.App/Web/wwwroot/vendor/`; VT323 `VT323-Regular.ttf` (statt woff2, keine Konvertierungswerkzeuge nötig) + `OFL.txt` in `src/CctvTray.App/Web/wwwroot/fonts/` (research.md › R3, R13; nichts zur Laufzeit vom CDN)
- [x] T006 [P] Add `.editorconfig` (C#-Konventionen, 4 Spaces, UTF-8) and extend `.gitignore` (`publish/`, `Releases/`, `*.nupkg`) in the repository root
- [x] T007 [P] Create retro tray and app icons (per `tools/make-icons.ps1`, deterministisch) (Überwachungskamera-Silhouette, 16/20/24/32/48/256 px, helle und dunkle Variante für den Tray) in `src/CctvTray.App/Assets/tray-light.ico`, `src/CctvTray.App/Assets/tray-dark.ico`, `src/CctvTray.App/Assets/app.ico`
- [x] T008 [P] Create CI workflow `.github/workflows/build.yml` (windows-latest; setup-dotnet 10.0.x; `dotnet build CctvTray.slnx -c Release`; `dotnet test CctvTray.slnx`; setup-node 24; `node --test "src/CctvTray.App/Web/tests/*.test.mjs"` – Node 24 akzeptiert keinen Ordner als Argument)

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Konfiguration, Logging, App-Host, Tray-Grundgerüst, WebView-Host mit Stream-Proxy und Bridge, die alle Stories brauchen

**⚠️ CRITICAL**: No user story work can begin until this phase is complete

- [x] T009 [P] Create settings records with defaults in `src/CctvTray.Core/Settings/AppSettings.cs`: `AppSettings` (data-model.md › AppSettings.schemaVersion, AppSettings.cameras, AppSettings.hotkey, AppSettings.snapshotFolder, AppSettings.lastUpdateCheckUtc), `Camera` (data-model.md › Camera.id, Camera.name, Camera.streamUrl, Camera.enabled, Camera.sourcePageUrl), `FlyoutSettings` (data-model.md › FlyoutSettings.widthDip), `AppearanceSettings` + enum `ColorLook` (data-model.md › AppearanceSettings.colorLook, AppearanceSettings.osd, AppearanceSettings.scanlines, AppearanceSettings.curvature, AppearanceSettings.flicker, AppearanceSettings.switchGlitch), `PlaybackSettings` (data-model.md › PlaybackSettings.graceSeconds, PlaybackSettings.retrySeconds, PlaybackSettings.stallSeconds, PlaybackSettings.sequencerSeconds); plus `SettingsJsonContext` (System.Text.Json Source-Generator, camelCase, Enums als camelCase-Strings, kompatibel zu contracts/settings.schema.json) in `src/CctvTray.Core/Settings/SettingsJsonContext.cs`
- [x] T010 [P] Implement `UrlNormalizer` (Normalisierung für Duplikatprüfung gemäß data-model.md › Camera.streamUrl, Abschnitt „Normalisierung“) in `src/CctvTray.Core/Discovery/UrlNormalizer.cs`
- [x] T011 [P] Unit tests for `UrlNormalizer` (Groß-/Kleinschreibung, Standard-Port, `session`/`cookieCheck`/`token`/`_HLS_*` entfernen, Fragment, andere Query-Parameter bleiben) in `tests/CctvTray.Core.Tests/Discovery/UrlNormalizerTests.cs`
- [x] T012 Implement `SettingsValidator` returning German error messages in `src/CctvTray.Core/Settings/SettingsValidator.cs`, enforcing data-model.md › AppSettings.schemaVersion, AppSettings.cameras (max. 32, eindeutige Camera.id, eindeutige normalisierte Camera.streamUrl via `UrlNormalizer`), Camera.name, Camera.streamUrl, Camera.sourcePageUrl, FlyoutSettings.widthDip (nur Untergrenze; die 80-%-Obergrenze wird zur Laufzeit erzwungen), PlaybackSettings.graceSeconds, PlaybackSettings.retrySeconds, PlaybackSettings.stallSeconds, PlaybackSettings.sequencerSeconds, AppSettings.hotkey (Muster aus contracts/settings.schema.json), AppSettings.snapshotFolder (absoluter Pfad, falls gesetzt)
- [x] T013 Implement `SettingsStore` in `src/CctvTray.Core/Settings/SettingsStore.cs` and migration chain `src/CctvTray.Core/Settings/SettingsMigrations.cs` (research.md › R9): Pfad injizierbar (Standard `%AppData%\CCTV Tray\settings.json`); fehlende Datei → Standardwerte; Parse-/Validierungsfehler → Datei **unverändert** lassen, `.bak` bzw. Standardwerte benutzen, `IsFileInvalid` + Fehlertext setzen; `Save` atomar (`.tmp` + `File.Replace` mit `.bak`) und gesperrt, solange `IsFileInvalid`; Event `Changed`
- [x] T014 [P] Unit tests for `SettingsValidator` and `SettingsStore` (Roundtrip, fehlende Datei, Syntaxfehler lässt Datei byte-identisch, `.bak`-Fallback, Duplikate, Grenzwerte, unbekannte höhere `schemaVersion`, Speichern gesperrt bei ungültiger Datei) in `tests/CctvTray.Core.Tests/Settings/SettingsValidatorTests.cs` and `tests/CctvTray.Core.Tests/Settings/SettingsStoreTests.cs`
- [x] T015 [P] Implement `ProxyUrl` (`ToProxy`, `TryParse`, zueinander invers) and `ProxyWhitelist` (Hosts aus Kameras + per Redirect/Playlist erreichte Hosts, Neuaufbau bei Config-Änderung, temporäre Freigaben für Vorschau-Sitzungen) per contracts/stream-proxy.md in `src/CctvTray.Core/Playback/ProxyUrl.cs` and `src/CctvTray.Core/Playback/ProxyWhitelist.cs`
- [x] T016 [P] Unit tests for `ProxyUrl`/`ProxyWhitelist` (Beispieltabelle aus contracts/stream-proxy.md, Port, IPv6 `[::1]`, percent-encodete Segmente, Query mit `session=`, ungültige Proxy-URLs) in `tests/CctvTray.Core.Tests/Playback/ProxyUrlTests.cs` and `tests/CctvTray.Core.Tests/Playback/ProxyWhitelistTests.cs`
- [x] T017 [P] Implement ES module `toProxy(url)` in `src/CctvTray.App/Web/wwwroot/js/proxy-url.js` and `node --test` cases identical to T016 in `src/CctvTray.App/Web/tests/proxy-url.test.mjs`
- [x] T018 Implement entry point and app bootstrap in `src/CctvTray.App/Program.cs` and `src/CctvTray.App/App.xaml` / `src/CctvTray.App/App.xaml.cs`: `[STAThread] Main`, `VelopackApp.Build().Run()` als erste Anweisung, Generic Host (DI), Serilog-File-Sink unter `%AppData%\CCTV Tray\logs` (1 MB × 5 Dateien, research.md › R13), globale Handler (`DispatcherUnhandledException` handled + Log, `TaskScheduler.UnobservedTaskException`, `AppDomain.UnhandledException`), `ShutdownMode=OnExplicitShutdown`, kein Hauptfenster
- [x] T019 [P] Create shared retro WPF theme (dunkler Hintergrund, Phosphor-Akzent, VT323 bzw. Consolas für Überschriften, Buttons/TextBox/ListView/Checkbox/ContextMenu-Styles) in `src/CctvTray.App/Themes/Retro.xaml` and merge it in `src/CctvTray.App/App.xaml`
- [x] T020 Implement `TrayIconService` (H.NotifyIcon `TaskbarIcon`, Icon passend zum hellen bzw. dunklen Windows-Theme, Tooltip, Event `LeftClicked`, minimales Kontextmenü „Beenden“, `ShowNotification(title, text, action?)`) in `src/CctvTray.App/Tray/TrayIconService.cs`
- [x] T021 Implement `WebViewHost` in `src/CctvTray.App/Web/WebViewHost.cs` (research.md › R1, R14): gemeinsames `CoreWebView2Environment` (UserDataFolder `%LocalAppData%\CCTV Tray\WebView2`), `SetVirtualHostNameToFolderMapping("app.cctv.invalid", wwwroot)`, Einstellungen (DevTools nur Debug, keine Kontextmenüs, keine Statusleiste, Accelerator-Keys nur Debug), `NavigationStarting` außerhalb von `app.cctv.invalid` abbrechen, `NewWindowRequested` ablehnen, Registrierung des `StreamProxyHandler`
- [x] T022 Implement `StreamProxyHandler` per contracts/stream-proxy.md in `src/CctvTray.App/Web/StreamProxyHandler.cs`: Filter `https://proxy.cctv.invalid/*` (alle SourceKinds), Deferral + async, `HttpClient`/`SocketsHttpHandler` mit eigenem `CookieContainer` pro Kamera-Host-Gruppe, max. 5 Redirects (Ziel-Host in `ProxyWhitelist`), Timeout 10 s, Antwort-Body gestreamt, nur erlaubte Header + `Cache-Control: no-store`, `403`/`405`/`502` + `X-Cctv-Error`, Methode `ResetSessions()` (Cookies verwerfen bei `streams.stop`)
- [x] T023 Implement `BridgeDispatcher` with typed message records for all types in contracts/webview-bridge.md (Host → Web und Web → Host, `v:1`), Source-Prüfung auf `https://app.cctv.invalid/`, unbekannte Typen nur loggen, `log`-Nachrichten in Serilog (gekürzt auf 4 KB) in `src/CctvTray.App/Web/BridgeDispatcher.cs`, plus JS-Gegenstück `send(type, payload)` / `on(type, handler)` in `src/CctvTray.App/Web/wwwroot/js/bridge.js`

**Checkpoint**: Foundation ready – `dotnet test` und `node --test` grün, App startet mit Tray-Icon und „Beenden“.

---

## Phase 3: User Story 1 – Kameras im Retro-Raster ansehen (Priority: P1) 🎯 MVP

**Goal**: Tray-Klick öffnet unten rechts ein Flyout mit allen Kameras live im dynamischen Raster, mit OSD, CRT-Effekten, NO-SIGNAL-Rauschen, Neuversuch und Nachlauf/Stopp.

**Independent Test**: `settings.json` mit den vier hofkamera-Streams von Hand anlegen, App starten, Tray-Icon klicken → quickstart.md V1–V5.

### Tests for User Story 1

- [x] T024 [P] [US1] `node --test` cases for `layoutFor(n)` (0, 1, 2, 3, 4, 5, 9, 12 Kameras) in `src/CctvTray.App/Web/tests/grid-layout.test.mjs`
- [x] T025 [P] [US1] `node --test` cases for the tile reducer (alle Übergänge aus data-model.md › 6.1 TileState, Connecting-Timeout 15 s, Stall nach data-model.md › PlaybackSettings.stallSeconds, Retry nach data-model.md › PlaybackSettings.retrySeconds, `stop` aus jedem Zustand, `network.resume` → sofortiger Retry) mit injizierbarer Uhr in `src/CctvTray.App/Web/tests/tile-state.test.mjs`
- [x] T026 [P] [US1] Unit tests for `StreamLifecycle` (alle Übergänge aus data-model.md › 6.2, Öffnen während Grace ohne Neustart, data-model.md › PlaybackSettings.graceSeconds = 0 → direkt Stopped) using `FakeTimeProvider` in `tests/CctvTray.Core.Tests/Playback/StreamLifecycleTests.cs`
- [x] T027 [P] [US1] Unit tests for `FlyoutPlacement` (Taskleiste unten/oben/links/rechts, Auto-Hide, zwei Monitore mit negativen Koordinaten, DPI 1.0/1.5/2.0, Begrenzung auf 80 % der Arbeitsfläche, Mindestbreite nach data-model.md › FlyoutSettings.widthDip, Icon-Rechteck `null` → Fallback Hauptaufgabenleiste) in `tests/CctvTray.Core.Tests/Placement/FlyoutPlacementTests.cs`

### Implementation for User Story 1

- [x] T028 [P] [US1] Implement pure `layoutFor(n)` per data-model.md › 6.4 GridLayout in `src/CctvTray.App/Web/wwwroot/js/grid-layout.js`
- [x] T029 [P] [US1] Implement pure tile reducer per data-model.md › 6.1 TileState in `src/CctvTray.App/Web/wwwroot/js/tile-state.js`
- [x] T030 [P] [US1] Implement `StreamLifecycle` (`Running`/`Grace`/`Stopped`, Events `StartStreams`/`StopStreams`, `TimeProvider`) per data-model.md › 6.2 and data-model.md › PlaybackSettings.graceSeconds in `src/CctvTray.Core/Playback/StreamLifecycle.cs`
- [x] T031 [P] [US1] Implement pure `FlyoutPlacement.Compute(...)` per data-model.md › 6.6 and research.md › R4 (16:9, 8 DIP Abstand, Ecke = Taskleistenkante × Tray-Seite) in `src/CctvTray.Core/Placement/FlyoutPlacement.cs`
- [x] T032 [P] [US1] Win32 interop via `LibraryImport` (`Shell_NotifyIconGetRect`, `MonitorFromRect`, `GetMonitorInfo`, `GetDpiForMonitor`, `SHAppBarMessage` `ABM_GETTASKBARPOS`/`ABM_GETSTATE`, `SetWindowPos`, `SetForegroundWindow`, `GetWindowLong`/`SetWindowLong` für `WS_EX_TOOLWINDOW`) in `src/CctvTray.App/Platform/NativeMethods.cs`, with wrappers `src/CctvTray.App/Platform/MonitorInfo.cs`, `src/CctvTray.App/Platform/NotifyIconRect.cs`, `src/CctvTray.App/Platform/AppBar.cs`
- [x] T033 [US1] Create `FlyoutWindow` (rahmenlos, `ShowInTaskbar=false`, `WS_EX_TOOLWINDOW`, schwarzer Hintergrund, dünner Monitor-Rahmen, WebView2-Control füllt die Fläche, lädt `https://app.cctv.invalid/monitor.html`) in `src/CctvTray.App/Flyout/FlyoutWindow.xaml` and `src/CctvTray.App/Flyout/FlyoutWindow.xaml.cs`
- [x] T034 [US1] Implement `FlyoutController` in `src/CctvTray.App/Flyout/FlyoutController.cs` (research.md › R5, R6): `Toggle()` mit 250-ms-Schutz gegen das Deaktivierungs-Race, Positionierung über `FlyoutPlacement` + `SetWindowPos` in physischen Pixeln, `Deactivated` → ausblenden, Esc-Anforderung aus dem Web → ausblenden; steuert `StreamLifecycle` (open/close), sendet `visibility`, `streams.start`, `streams.stop` über `BridgeDispatcher`, ruft `TrySuspendAsync`/`Resume` und `StreamProxyHandler.ResetSessions()` auf
- [x] T035 [US1] Create `monitor.html` and `src/CctvTray.App/Web/wwwroot/css/layout.css` in `src/CctvTray.App/Web/wwwroot/`: CSS-Grid aus `layoutFor`, Zellen „NO CAMERA“, Leerzustand „NO CAMERAS – Rechtsklick aufs Tray-Icon → Kameras verwalten“ mit Knopf (sendet `cameras.manage`), ES-Module-Einbindung, Content-Security-Policy (`default-src 'self'; media-src 'self' blob:; connect-src 'self' https://proxy.cctv.invalid; worker-src blob:; object-src 'none'; base-uri 'none'; form-action 'none'`)
- [x] T036 [P] [US1] Create OSD styles (`@font-face` VT323, weiße Schrift mit 1 px schwarzer Kontur, Positionen oben links Kanal/Name, unten links Datum/Uhrzeit, oben rechts `● REC` mit 1-Hz-Blinken) in `src/CctvTray.App/Web/wwwroot/css/osd.css`
- [x] T037 [P] [US1] Create CRT effects per research.md › R3 (Scanlines, Wölbung/Vignette, Flimmern mit `prefers-reduced-motion`-Ausnahme, Farb-Look-Filterklassen) as `<body>`-Klassen `fx-scanlines`, `fx-curvature`, `fx-flicker`, `fx-osd`, `look-original|look-blackWhite|look-phosphorGreen` in `src/CctvTray.App/Web/wwwroot/css/crt.css`
- [x] T038 [P] [US1] Implement shared snow generator (160×90-Canvas, ~20 fps, `image-rendering: pixelated`, läuft nur bei ≥ 1 Abonnent und sichtbarem Flyout) in `src/CctvTray.App/Web/wwwroot/js/noise.js`
- [x] T039 [US1] Implement tile component in `src/CctvTray.App/Web/wwwroot/js/tile.js`: `<video muted playsinline>`, eigene `Hls`-Instanz (Konfiguration research.md › R13, `xhrSetup` → `toProxy`), Events → Reducer aus `tile-state.js`, Stall-Watchdog über `requestVideoFrameCallback`, Retry-Timer, OSD (`CAM nn` + data-model.md › Camera.name in Großbuchstaben, `TT.MM.JJJJ HH:MM:SS` sekündlich, `● REC` nur im Zustand `live`), Overlays `CONNECTING…`/`NO SIGNAL` mit Rauschen, sendet `tile.state` mit `reason`
- [x] T040 [US1] Implement page controller in `src/CctvTray.App/Web/wwwroot/js/main.js`: `ready` mit `Hls.version` senden; auf `config` Raster aufbauen (Kacheln unveränderter Kameras laufen weiter), Appearance-Klassen setzen; `streams.start`/`streams.stop`, `visibility` (Rauschen/Uhr pausieren), `network.resume`; `window.onerror`/`unhandledrejection` → `log`
- [x] T041 [US1] Wire US1 in `src/CctvTray.App/App.xaml.cs` (bzw. `src/CctvTray.App/AppCompositionRoot.cs`): Settings laden; `TrayIconService.LeftClicked` → `FlyoutController.Toggle()`; `config`-Nachricht aus `AppSettings` bauen (nur data-model.md › Camera.enabled = true, Kanal = Position unter den aktivierten, max. 9 im Raster); bei `SettingsStore.IsFileInvalid` Tray-Benachrichtigung mit Fehlertext (FR-035)
- [x] T042 [US1] Implement `PowerEvents` (`SystemEvents.PowerModeChanged` Resume, `NetworkChange.NetworkAvailabilityChanged` → `network.resume` an die WebView) in `src/CctvTray.App/Platform/PowerEvents.cs`

**Checkpoint**: MVP – quickstart.md V1–V5 bestehen; mit von Hand gepflegter `settings.json` nutzbar.

---

## Phase 4: User Story 2 – Einzelne Kamera groß ansehen (Priority: P1)

**Goal**: Klick auf eine Kachel → Einzelansicht im ganzen Flyout; Esc/Doppelklick zurück; Tasten 1–9 und Pfeiltasten; Ton nur hier; Bildstörung beim Umschalten; Bedienleiste.

**Independent Test**: quickstart.md V6, V7.

### Tests for User Story 2

- [x] T043 [P] [US2] `node --test` cases for view state (Grid→Single per Klick/Enter/1–9, Pfeile mit Umlauf, Esc/Doppelklick zurück, Verlassen setzt Ton aus, Kanal ohne Kamera wird ignoriert) per data-model.md › 6.3 ViewState.mode, ViewState.focusedChannel, ViewState.audioOn in `src/CctvTray.App/Web/tests/view-state.test.mjs`

### Implementation for User Story 2

- [x] T044 [P] [US2] Implement pure view-state reducer per data-model.md › 6.3 (ViewState.mode, ViewState.focusedChannel, ViewState.audioOn, ViewState.sequencer) in `src/CctvTray.App/Web/wwwroot/js/view-state.js`
- [x] T045 [US2] Implement single view in `src/CctvTray.App/Web/wwwroot/js/main.js` and `src/CctvTray.App/Web/wwwroot/css/layout.css`: dasselbe `<video>`-Element per CSS-Grid auf volle Fläche (kein Neuladen, research.md › R2), Klick/Doppelklick/Tastatur gemäß contracts/ui-contract.md › Flyout – Tastatur/Maus, Esc im Raster → Schließen-Anforderung an den Host
- [x] T046 [P] [US2] Add ≤ 300 ms switch-glitch keyframes (Versatz, Helligkeitsspitze, RGB-Split), aktiv nur mit data-model.md › AppearanceSettings.switchGlitch, in `src/CctvTray.App/Web/wwwroot/css/crt.css` and trigger it on every view/camera switch in `src/CctvTray.App/Web/wwwroot/js/main.js`
- [x] T047 [US2] Implement audio toggle (`M`, Lautsprecher-Knopf; nur fokussierte Kamera `muted=false`; Rücksetzen beim Verlassen der Einzelansicht und bei `visibility:false`; OSD `AUDIO ON`) in `src/CctvTray.App/Web/wwwroot/js/main.js` and `src/CctvTray.App/Web/wwwroot/js/tile.js`
- [x] T048 [US2] Add bezel control bar to `src/CctvTray.App/Web/wwwroot/monitor.html` with styles in `src/CctvTray.App/Web/wwwroot/css/layout.css`: Pin und Zahnrad oben rechts (senden `pin.toggle`/`settings.open`), Ton/SEQ/Snapshot unten rechts nur in der Einzelansicht (SEQ/Snapshot deaktiviert bis US5/US6), Ausblenden nach 3 s ohne Mausbewegung (FR-026)
- [x] T049 [US2] Add HTML tile context menu (Raster: Einzelansicht, Snapshot; Einzelansicht: Snapshot, Ton, Sequencer, Zurück zum Raster) per contracts/ui-contract.md in `src/CctvTray.App/Web/wwwroot/js/context-menu.js`

**Checkpoint**: US1 + US2 = vollständiger Betrachter (beide P1).

---

## Phase 5: User Story 4 – Flyout anpinnen, Größe und Position (Priority: P2)

**Goal**: Pin hält das Flyout offen und im Vordergrund; Resize in 16:9 von oben/links, unten rechts verankert, Größe gespeichert; korrekte Ecke bei allen Taskleistenpositionen und Monitorwechseln.

**Independent Test**: quickstart.md V10, V17.

- [x] T050 [US4] Implement pin state in `src/CctvTray.App/Flyout/FlyoutController.cs` (nicht persistiert, startet abgepinnt; angepinnt → `Topmost=true`, `Deactivated` und Esc im Raster ignorieren; Tray-Klick schließt weiterhin), handle `pin.toggle`, and add Host→Web message `pin.state { pinned }` to `specs/001-cctv-tray/contracts/webview-bridge.md`, `src/CctvTray.App/Web/BridgeDispatcher.cs` and the pin button in `src/CctvTray.App/Web/wwwroot/js/main.js`
- [x] T051 [US4] Implement resizing in `src/CctvTray.App/Flyout/FlyoutWindow.xaml.cs`: `WM_NCHITTEST`-Hook nur für obere Kante, linke Kante und obere linke Ecke, `WM_SIZING` erzwingt 16:9 mit verankerter rechter/unterer Kante, Mindestgröße nach data-model.md › FlyoutSettings.widthDip, Obergrenze 80 % der Arbeitsfläche; am Ende des Ziehens (debounced) data-model.md › FlyoutSettings.widthDip über `SettingsStore` speichern
- [x] T052 [US4] Handle `WM_DPICHANGED` and `SystemEvents.DisplaySettingsChanged` in `src/CctvTray.App/Flyout/FlyoutController.cs`: offenes Flyout per `FlyoutPlacement` neu positionieren und auf die erlaubte Größe begrenzen (Edge Case Monitor-/DPI-Wechsel)

**Checkpoint**: quickstart.md V10 und V17 bestehen.

---

## Phase 6: User Story 7 – Tray-Menü, Autostart, Hotkey, Updates (Priority: P2)

**Goal**: Vollständiges Tray-Menü, Single-Instance, globaler Hotkey, Autostart, Einstellungsdialog, Auto-Update über GitHub Releases inklusive Release-Pipeline.

**Independent Test**: quickstart.md V15, V16, V18, V19.

### Tests for User Story 7

- [x] T053 [P] [US7] Unit tests for `HotkeyParser` (`Ctrl+Alt+K`, Reihenfolge egal, `Win+F12`, leerer String = aus, ungültige Kombis, Round-Trip `ToString`) per data-model.md › AppSettings.hotkey in `tests/CctvTray.Core.Tests/Input/HotkeyParserTests.cs`

### Implementation for User Story 7

- [x] T054 [P] [US7] Implement `HotkeyParser` (String → Modifier-Flags + Virtual-Key, ohne Windows-Abhängigkeit) per data-model.md › AppSettings.hotkey in `src/CctvTray.Core/Input/HotkeyParser.cs`
- [x] T055 [US7] Implement `SingleInstance` (Mutex `Local\CCTVTray-{GUID}`, NamedPipe-Nachricht `show`, zweite Instanz beendet sich) in `src/CctvTray.App/Platform/SingleInstance.cs` and wire it plus the command-line switches `--autostart`/`--show` per contracts/ui-contract.md › Kommandozeile in `src/CctvTray.App/Program.cs`
- [x] T056 [US7] Implement `HotkeyService` (`RegisterHotKey` auf `HWND_MESSAGE`-Fenster mit `MOD_NOREPEAT`, Toggle des Flyouts, Neuregistrierung bei Änderung, Konflikt → einmalige Tray-Benachrichtigung) in `src/CctvTray.App/Platform/HotkeyService.cs`
- [x] T057 [P] [US7] Implement `AutostartService` (HKCU-Run-Wert `CCTV Tray` = Velopack-Root-Stub + `--autostart`, Zustand wird immer aus der Registry gelesen, research.md › R10) in `src/CctvTray.App/Platform/AutostartService.cs`
- [x] T058 [US7] Build the full context menu per contracts/ui-contract.md › Kontextmenü (ohne Untermenü „Darstellung“, das kommt in US8) in `src/CctvTray.App/Tray/TrayMenu.xaml` and `src/CctvTray.App/Tray/TrayMenu.xaml.cs`: Monitor öffnen, Kameras verwalten… (Platzhalter bis US3), Einstellungen…, Autostart (Häkchen), Konfiguration öffnen (Standard-Editor), Konfiguration neu laden (Fehler → Benachrichtigung, Config an WebView senden), Nach Updates suchen, Über, Beenden
- [x] T059 [P] [US7] Create `AboutWindow` (Version, Lizenzen hls.js Apache-2.0 und VT323 OFL, Link zum Repo) in `src/CctvTray.App/Dialogs/AboutWindow.xaml` and `src/CctvTray.App/Dialogs/AboutWindow.xaml.cs`
- [x] T060 [US7] Create `SettingsWindow` + `SettingsViewModel` (CommunityToolkit.Mvvm) editing data-model.md › PlaybackSettings.graceSeconds, PlaybackSettings.retrySeconds, PlaybackSettings.stallSeconds, PlaybackSettings.sequencerSeconds, AppSettings.hotkey (Eingabefeld, das die gedrückte Kombination aufnimmt), AppSettings.snapshotFolder (Ordnerauswahl); Validierung über `SettingsValidator`; Speichern → Config an WebView + Hotkey neu registrieren; auch über `settings.open` aus der WebView in `src/CctvTray.App/Dialogs/SettingsWindow.xaml`, `src/CctvTray.App/Dialogs/SettingsWindow.xaml.cs`, `src/CctvTray.App/Dialogs/SettingsViewModel.cs`
- [x] T061 [US7] Implement `UpdateService` per research.md › R12 in `src/CctvTray.App/Updates/UpdateService.cs`: `UpdateManager` + `GithubSource` (Repo-URL aus MSBuild-Property `UpdateRepoUrl` in `src/CctvTray.App/CctvTray.App.csproj`, Platzhalter bis zur Repo-Anlage), automatische Prüfung beim Start nur wenn data-model.md › AppSettings.lastUpdateCheckUtc älter als 24 h, manuelle Prüfung, Download im Hintergrund, Benachrichtigung „Neu starten und aktualisieren“ → `ApplyUpdatesAndRestart`; ohne Installation (Dev) und offline still (nur Log), manuell mit Meldung
- [x] T062 [P] [US7] Create release workflow `.github/workflows/release.yml` (Push auf `main` mit neuer `<Version>` ohne vorhandenes Tag, plus `workflow_dispatch`: `dotnet publish src/CctvTray.App -c Release -r win-x64 --self-contained -o publish`; `vpk download github`; `vpk pack --packId CCTVTray --packTitle "CCTV Tray" --packVersion ${tag} --mainExe CCTVTray.exe --framework webview2 --icon src/CctvTray.App/Assets/app.ico`; `vpk upload github --publish --tag v${version}`)
- [x] T063 [US7] Show tray tooltip `CCTV Tray – n Kameras (m live)` from `tile.state` messages in `src/CctvTray.App/Tray/TrayIconService.cs`

**Checkpoint**: quickstart.md V15, V16, V18 bestehen; V19 nach dem ersten Release (T081).

---

## Phase 7: User Story 3 – Kameras verwalten und automatisch erkennen (Priority: P2)

**Goal**: Kameras per Dialog hinzufügen/bearbeiten/sortieren/löschen (mit Live-Vorschau) und per Webseiten-Mitschnitt automatisch erkennen.

**Independent Test**: quickstart.md V11, V12, V13.

### Tests for User Story 3

- [x] T064 [P] [US3] Unit tests for `PlaylistClassifier` (Master mit `#EXT-X-STREAM-INF` vs. Media-Playlist, Varianten eines Masters werden entfernt, Deduplizierung über `UrlNormalizer`, Fixture der hofkamera-Master-Playlist) in `tests/CctvTray.Core.Tests/Discovery/PlaylistClassifierTests.cs` with fixtures in `tests/CctvTray.Core.Tests/Discovery/Fixtures/`
- [x] T065 [P] [US3] Unit tests for `NameSuggester` (`/hls/cam1/index.m3u8` → „Cam1“, generische Segmente wie `hls`/`live`/`stream` → Seitentitel + Nummer, Kürzung auf data-model.md › Camera.name) in `tests/CctvTray.Core.Tests/Discovery/NameSuggesterTests.cs`

### Implementation for User Story 3

- [x] T066 [P] [US3] Implement `PlaylistClassifier` per research.md › R8 in `src/CctvTray.Core/Discovery/PlaylistClassifier.cs`
- [x] T067 [P] [US3] Implement `NameSuggester` per research.md › R8, Ergebnis gültig nach data-model.md › Camera.name, in `src/CctvTray.Core/Discovery/NameSuggester.cs`
- [x] T068 [P] [US3] Create single-tile preview page reusing `tile.js` (OSD/Effekte aus, `streams.start`/`streams.stop`, meldet `tile.state`) in `src/CctvTray.App/Web/wwwroot/preview.html` and `src/CctvTray.App/Web/wwwroot/js/preview.js`
- [x] T069 [US3] Create `CameraEditWindow` + ViewModel (Name, Stream-URL, Live-Vorschau über `preview.html` mit temporärer `ProxyWhitelist`-Freigabe, Statusanzeige aus `tile.state`; Validierung von data-model.md › Camera.name und Camera.streamUrl; Speichern auch bei fehlgeschlagener Vorschau, FR-031) in `src/CctvTray.App/Dialogs/CameraEditWindow.xaml`, `src/CctvTray.App/Dialogs/CameraEditWindow.xaml.cs`, `src/CctvTray.App/Dialogs/CameraEditViewModel.cs`
- [x] T070 [US3] Create `CamerasWindow` + ViewModel (Liste mit Kanal, Name, Status; Hinzufügen/Bearbeiten/Löschen, Auf/Ab sortieren, Schalter data-model.md › Camera.enabled, Hinweis bei mehr als 9 aktivierten Kameras, Knopf „Von Webseite erkennen…“; Speichern über `SettingsStore` → Config an Flyout; gesperrt mit Hinweis, solange die Datei ungültig ist) in `src/CctvTray.App/Dialogs/CamerasWindow.xaml`, `src/CctvTray.App/Dialogs/CamerasWindow.xaml.cs`, `src/CctvTray.App/Dialogs/CamerasViewModel.cs`, and hook up the menu item from T058 plus `cameras.manage` from the WebView
- [x] T071 [US3] Implement `StreamDiscoveryService` per research.md › R8 in `src/CctvTray.App/Discovery/StreamDiscoveryService.cs`: eigenes `CoreWebView2Environment` (InPrivate, eigener UserDataFolder) auf einem unsichtbaren Fenster, `AddWebResourceRequestedFilter("*", All, SourceKinds.All)` + `WebResourceResponseReceived` (Pfad `.m3u8` oder HLS-Content-Type), max. 15 s nach `NavigationCompleted`, `CancellationToken`, keine Interaktion bzw. Skript-Injektion; Playlists laden → `PlaylistClassifier` → Liste aus data-model.md › 6.5 DiscoveryResult.streamUrl, DiscoveryResult.suggestedName, DiscoveryResult.isMaster, DiscoveryResult.alreadyConfigured, DiscoveryResult.selected; Umgebung danach freigeben
- [x] T072 [US3] Create `DiscoveryWindow` + ViewModel (URL-Eingabe, Fortschritt mit Abbrechen, Ergebnisliste mit Checkbox, editierbarem Namen und kleiner Vorschau; Leer-Ergebnis → Meldung mit Hinweis auf Cookie-Banner/Login und Knopf „Manuell hinzufügen“; Übernahme legt Kameras mit data-model.md › Camera.sourcePageUrl an, ohne Duplikate) in `src/CctvTray.App/Dialogs/DiscoveryWindow.xaml`, `src/CctvTray.App/Dialogs/DiscoveryWindow.xaml.cs`, `src/CctvTray.App/Dialogs/DiscoveryViewModel.cs`

**Checkpoint**: quickstart.md V11–V13 bestehen; Kameras lassen sich ohne Dateibearbeitung einrichten.

---

## Phase 8: User Story 8 – Darstellung anpassen (Priority: P3)

**Goal**: Farb-Look und jeder Effekt einzeln über das Tray-Menü schaltbar, sofort wirksam und gespeichert.

**Independent Test**: quickstart.md V14.

- [x] T073 [US8] Add submenu „Darstellung“ (Radio-Gruppe data-model.md › AppearanceSettings.colorLook; Häkchen AppearanceSettings.osd, AppearanceSettings.scanlines, AppearanceSettings.curvature, AppearanceSettings.flicker, AppearanceSettings.switchGlitch) in `src/CctvTray.App/Tray/TrayMenu.xaml`; Speichern über `SettingsStore` und sofortige `config`-Nachricht; `main.js` wendet die `<body>`-Klassen aus T037 ohne Neuladen an in `src/CctvTray.App/Web/wwwroot/js/main.js`

**Checkpoint**: V14 besteht.

---

## Phase 9: User Story 5 – Sequencer (Priority: P3)

**Goal**: Die Einzelansicht schaltet automatisch reihum durch alle erreichbaren Kameras.

**Independent Test**: quickstart.md V8.

- [x] T074 [P] [US5] `node --test` cases for the sequencer (Intervall nach data-model.md › PlaybackSettings.sequencerSeconds, überspringt `nosignal`, alle offline → bleibt stehen, Stopp bei manueller Wahl/Raster) in `src/CctvTray.App/Web/tests/sequencer.test.mjs`
- [x] T075 [US5] Implement sequencer (reiner Kern + Timer-Hülle) in `src/CctvTray.App/Web/wwwroot/js/sequencer.js` and integrate it in `src/CctvTray.App/Web/wwwroot/js/main.js`: Taste `S`, SEQ-Knopf aktivieren, OSD `SEQ`, data-model.md › ViewState.sequencer, Bildstörung beim Wechsel

**Checkpoint**: V8 besteht.

---

## Phase 10: User Story 6 – Snapshot (Priority: P3)

**Goal**: Aktuelles Rohbild einer Kamera als PNG speichern.

**Independent Test**: quickstart.md V9.

- [x] T076 [P] [US6] Implement `SnapshotFileName` (`<Kameraname>_<yyyy-MM-dd_HH-mm-ss>.png`, ungültige Zeichen → `_`, bei Kollision Suffix `_2`, `_3` …) in `src/CctvTray.Core/Snapshots/SnapshotFileName.cs` with tests in `tests/CctvTray.Core.Tests/Snapshots/SnapshotFileNameTests.cs`
- [x] T077 [US6] Implement JS snapshot (Offscreen-Canvas `videoWidth × videoHeight` ohne Filter, `toBlob('image/png')` → Base64 → `snapshot`; Taste `P`, Knopf, Kontextmenü; deaktiviert außerhalb von `live`; Blitz + OSD bei `snapshot.saved`/`snapshot.failed`) in `src/CctvTray.App/Web/wwwroot/js/snapshot.js` and wire it in `src/CctvTray.App/Web/wwwroot/js/main.js`
- [x] T078 [US6] Implement `SnapshotService` (Bridge-Nachricht `snapshot` verarbeiten, ≤ 20 MB, Zielordner data-model.md › AppSettings.snapshotFolder bzw. `MyPictures\CCTV Tray` anlegen, Datei schreiben, `snapshot.saved`/`snapshot.failed` antworten) in `src/CctvTray.App/Snapshots/SnapshotService.cs`

**Checkpoint**: V9 besteht; alle User Stories umgesetzt.

---

## Phase 11: Polish & Cross-Cutting Concerns

**Purpose**: Leistung, Sicherheit, Dauerbetrieb, Doku, erstes Release

- [x] T079 [P] Write `README.md` (Zweck, Screenshot, Installation, Bedienung, Konfigurationsdatei mit Verweis auf contracts/settings.schema.json, Build/Test, Lizenzen von Drittkomponenten) in the repository root
- [x] T080 Measure performance per quickstart.md V20 (4 × 1080p, CPU < 15 %) and proxy throughput; tune hls.js-Konfiguration in `src/CctvTray.App/Web/wwwroot/js/tile.js` and streaming in `src/CctvTray.App/Web/StreamProxyHandler.cs`, if needed; record results in `specs/001-cctv-tray/checklists/validation.md`
- [x] T081 GitHub repository `BenjaminBiber/CCTV-Tray` exists (vorab angelegt); set `UpdateRepoUrl` in `src/CctvTray.App/CctvTray.App.csproj`, raise `<Version>` in `Directory.Build.props` to `0.1.0`, then `0.1.1`, and verify install + update (quickstart.md V19, SC-008) — Teil 1 erledigt (UpdateRepoUrl gesetzt, `<Version>` 0.1.0, lokaler `vpk pack` erzeugt den Installer); Teil 2 erledigt: Release `v0.1.0` auf GitHub geprüft, Installer per `--silent` installiert und gestartet, `<Version>` auf `0.1.1` angehoben; Teil 3 erledigt (CCTV-0024): Release `v0.1.1` auf GitHub, Update von 0.1.0 auf 0.1.1 gefunden, geladen und angewendet, Kameras und Einstellungen erhalten (validation.md V19, SC-008)
- [x] T082 Security review of `src/CctvTray.App/Web/StreamProxyHandler.cs`, `src/CctvTray.App/Web/BridgeDispatcher.cs`, `src/CctvTray.App/Web/WebViewHost.cs`, `src/CctvTray.App/Discovery/StreamDiscoveryService.cs` against Constitution Prinzip IV (Whitelist, Source-Prüfung, Navigationssperre, keine Cookie-Lecks zwischen Discovery und Wiedergabe, CSP in `monitor.html`/`preview.html`)
- [ ] T083 Run all quickstart.md scenarios V1–V20 and the 7-day endurance test (SC-006: RAM < 300 MB, keine `Fatal`-Logs); record results in `specs/001-cctv-tray/checklists/validation.md` — Szenarien V1–V18 und V20 sind dort erfasst (V19 ist seit CCTV-0024 teilweise erfasst – Klick auf die Benachrichtigung nicht automatisiert prüfbar; der 7-Tage-Test ist offen, er läuft nach dem Release)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: keine Abhängigkeiten
- **Foundational (Phase 2)**: nach Setup, **blockiert alle User Stories**
- **US1 (Phase 3)**: nach Foundational – MVP
- **US2 (Phase 4)**: nach US1 (baut auf `monitor.html`, `tile.js`, `main.js` auf)
- **US4 (Phase 5)**: nach US1 (`FlyoutController`, `FlyoutWindow`); unabhängig von US2
- **US7 (Phase 6)**: nach Foundational + US1 (Toggle des Flyouts); T060 nutzt den Zahnrad-Knopf aus US2, ist aber auch ohne ihn über das Tray-Menü nutzbar
- **US3 (Phase 7)**: nach Foundational (Proxy, `tile.js` aus US1 für die Vorschau); Menüeintrag aus T058 (US7) oder Knopf aus T035
- **US8 (Phase 8)**: nach US1 (CSS-Klassen aus T037) und T058 (Tray-Menü)
- **US5 (Phase 9)**: nach US2 (Einzelansicht, View-State)
- **US6 (Phase 10)**: nach US2 (Einzelansicht/Kontextmenü); T076 jederzeit nach Setup
- **Polish (Phase 11)**: nach allen gewünschten Stories

### User Story Dependencies (Kurzform)

```text
Setup → Foundational → US1 ─┬─► US2 ─┬─► US5
                            │        └─► US6
                            ├─► US4
                            ├─► US7 ─► US8
                            └─► US3
```

### Within Each User Story

- Tests ([P]) zuerst schreiben, sie müssen fehlschlagen
- Reine Logik (Core/JS-Module) vor Interop und Views
- Views vor dem Zusammenstecken im Composition Root
- Story erst abschließen (Checkpoint), dann die nächste beginnen

### Parallel Opportunities

- Setup: T004–T008 parallel nach T001–T003
- Foundational: T009, T010/T011, T015/T016, T017, T019 parallel; T012 → T013 → T014; T021 → T022; T023 parallel zu T020
- US1: alle Tests T024–T027 und die reinen Module T028–T032, T036–T038 parallel; danach T033 → T034, T039 → T040 → T041
- Nach US1 können US2, US4, US7 und US3 von verschiedenen Personen/Agenten parallel umgesetzt werden (andere Dateien; einzige Überschneidung: `main.js`; bei paralleler Arbeit an US2/US4 abstimmen)
- T053/T054, T057, T059, T062 innerhalb von US7 parallel
- T064–T068 innerhalb von US3 parallel

---

## Parallel Example: User Story 1

```text
# Tests zuerst, parallel:
Task: "node --test cases for layoutFor(n) in src/CctvTray.App/Web/tests/grid-layout.test.mjs"
Task: "node --test cases for the tile reducer in src/CctvTray.App/Web/tests/tile-state.test.mjs"
Task: "Unit tests for StreamLifecycle in tests/CctvTray.Core.Tests/Playback/StreamLifecycleTests.cs"
Task: "Unit tests for FlyoutPlacement in tests/CctvTray.Core.Tests/Placement/FlyoutPlacementTests.cs"

# Danach reine Module und Styles parallel:
Task: "Implement layoutFor(n) in src/CctvTray.App/Web/wwwroot/js/grid-layout.js"
Task: "Implement tile reducer in src/CctvTray.App/Web/wwwroot/js/tile-state.js"
Task: "Implement StreamLifecycle in src/CctvTray.Core/Playback/StreamLifecycle.cs"
Task: "Implement FlyoutPlacement in src/CctvTray.Core/Placement/FlyoutPlacement.cs"
Task: "Win32 interop in src/CctvTray.App/Platform/NativeMethods.cs"
Task: "OSD styles in src/CctvTray.App/Web/wwwroot/css/osd.css"
Task: "CRT effects in src/CctvTray.App/Web/wwwroot/css/crt.css"
Task: "Snow generator in src/CctvTray.App/Web/wwwroot/js/noise.js"
```

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Phase 1 Setup → Phase 2 Foundational (Tests grün)
2. Phase 3 US1
3. **STOP and VALIDATE**: quickstart.md V1–V5 mit von Hand gepflegter `settings.json`
4. Ein lokaler Build reicht für den täglichen Gebrauch; Installer und Update kommen mit US7

### Incremental Delivery

1. Setup + Foundational → Fundament
2. US1 → MVP (Raster, Retro-Look, NO SIGNAL, Nachlauf)
3. US2 → Einzelansicht (beide P1 fertig = brauchbarer Betrachter)
4. US4 → Pin/Resize/Mehrmonitor
5. US7 → Menü, Hotkey, Autostart, **erster Release über GitHub/Velopack** (T081)
6. US3 → Kameradialog + Auto-Erkennung
7. US8, US5, US6 → Darstellungsmenü, Sequencer, Snapshot
8. Polish → Leistung, Sicherheit, Dauertest

---

## Notes

- [P] tasks = different files, no dependencies
- [Story] label maps task to specific user story for traceability
- Neue Dateien gegenüber plan.md › Project Structure: `js/view-state.js`, `js/context-menu.js`, `js/snapshot.js`, `js/preview.js`, `Themes/Retro.xaml`, `Snapshots/SnapshotService.cs`, `AppCompositionRoot.cs` – sie verfeinern die Struktur, ohne von ihr abzuweichen
- T050 erweitert contracts/webview-bridge.md um `pin.state`; der Contract wird im selben Task aktualisiert
- Commit nach jedem Task bzw. jeder logischen Gruppe (Conventional Commits, Constitution)
- An jedem Checkpoint anhalten und die Story einzeln prüfen
