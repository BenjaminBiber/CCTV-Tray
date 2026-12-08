# Validierung (quickstart.md)

Ergebnisse der Prüfszenarien V1–V20 aus `quickstart.md` für Version 0.1.0, Stand 2026-12-08 (Debug-Build,
Windows 11, zwei Monitore mit je 1920×1200 und 100 % Skalierung, WebView2 158).

Bedeutung der Ergebnisse:

- **bestanden**: automatisiert geprüft, Nachweis in der Spalte „Nachweis“.
- **teilweise**: der automatisierbare Teil ist bestanden; was darüber hinaus nur ein Mensch am Rechner prüfen
  kann, steht dabei („nicht automatisiert prüfbar“ mit Grund).
- **nicht automatisiert prüfbar**: braucht einen Menschen oder Eingriffe am Rechner (Grund in der Zeile).
- **offen**: kann erst nach dem Release geprüft werden.

Alle Läufe mit `CCTVTRAY_HOME=<temporärer Ordner>` und den CC-lizenzierten Test-Streams (Big Buck Bunny, Tears of
Steel) plus der absichtlich offline Adresse `…/hls/cam9/index.m3u8`; die Referenzkameras wurden nur in V11/V12
(Erkennung) angesprochen. Es liegen keine Bilder oder Videos fremder Webcams im Repo.

## Ergebnisse

| Szenario | Datum | Ergebnis | Nachweis |
|---|---|---|---|
| V1 | 2026-12-08 | teilweise | `CCTVTray.exe --dev-screenshot <ordner> --show` mit 3 Kameras: Flyout unten rechts 640×360 (`Flyout shown at (1272,784)-(1912,1144) … Ecke BottomRight`), `tile.state … live` für BUNNY und TEARS, Aufnahmen `grid.png`/`single.png` zeigen OSD (`CAM 01 BUNNY`, Datum/Uhrzeit) und die Wölbung der Ränder. Nicht automatisiert prüfbar: echter Tray-Klick (die Tray-Icon-Position liegt im Windows-Overflow) und das Ansehen des Bildes. |
| V2 | 2026-12-08 | teilweise | `tools/measure.ps1` und `--dev-toggle-test`: Fokusverlust schließt das Flyout, die Streams laufen im Nachlauf weiter, Wiederöffnen innerhalb der Frist meldet sofort `live` (Log „Flyout von außen geschlossen und wieder geöffnet“). Nicht automatisiert prüfbar: dass das Bild beim Öffnen „sofort“ sichtbar ist (Wahrnehmung). |
| V3 | 2026-12-08 | bestanden | `tools/measure.ps1 -OpenSeconds 60`: 70–130 s nach dem Schließen 0 Proxy-Antworten, CPU aller App-Prozesse 0,00 % (Ziel < 1 %); Arbeitsspeicher geschlossen 89 MB. Frühere Messung (CCTV-0020): `streams.stop` 60 s nach dem Schließen, danach `TrySuspendAsync: eingefroren`. |
| V4 | 2026-12-08 | bestanden | `cam9`: `tile.state … state=nosignal reason=http 404`, Log „NO SIGNAL (http 404), retry in 30 s“, Neuversuche um 12:11:18 → 12:11:58 (Takt 30 s), App läuft weiter. `nosignal.png` zeigt Schneerauschen und `NO SIGNAL`. |
| V5 | 2026-12-08 | teilweise | `--dev-resume` simuliert das Netzwerk-Ende: Log `network.resume`, Kachel OFFLINE geht sofort auf `connecting`, dann wieder `nosignal` (Quelle bleibt offline). Nicht automatisiert prüfbar: echtes Trennen des WLANs (würde die Verbindung des Rechners und des Laufs kappen); das 10-s-Fenster für `NO SIGNAL` beim Verbindungsverlust wurde nicht gemessen. |
| V6 | 2026-12-08 | teilweise | `--dev-screenshot` drückt `1` und `3` im Flyout: `single.png` zeigt Einzelansicht Kanal 1, `nosignal.png` Kanal 3. Pfeiltasten (mit Umlauf) und `Esc` → Raster sind in `view-state.test.mjs` geprüft. Nicht automatisiert prüfbar: echtes Klicken und Tippen im Flyout, Ansehen der Bildstörung. |
| V7 | 2026-12-08 | teilweise | `view-state.test.mjs`: Ton nur in der Einzelansicht umschaltbar, `Esc`/Kanalwechsel/unsichtbares Flyout schalten stumm. Nicht automatisiert prüfbar: dass tatsächlich Ton hörbar ist (die Test-Streams haben eine Tonspur, das Hören braucht einen Menschen). |
| V8 | 2026-12-08 | teilweise | `sequencer.test.mjs` (15 Fälle): Intervall 3–120 s, überspringt `nosignal`, alle offline → bleibt stehen, Stopp bei manueller Wahl. Nicht automatisiert prüfbar: der 25-s-Ablauf in der laufenden App mit echten Tasten. |
| V9 | 2026-12-08 | teilweise | `--dev-monitor --dev-snapshot`: Einzelansicht CAM 01, Snapshot-Knopf aktiv, Log `Snapshot gespeichert: …\Bilder\CCTV Tray\BUNNY_2026-12-08_12-04-59.png (848×480, 113430 Bytes)` und `snapshot.saved`; für CAM 03 (`nosignal`) ist der Knopf deaktiviert. Das Bild hat die Auflösung der Quelle (848×480 beim Test-Stream; 1920×1080 bei 1080p-Kameras); die Datei wurde nach der Prüfung gelöscht. Nicht automatisiert prüfbar: Blitz und OSD `SNAPSHOT SAVED`, Inhalt ohne Scanlines/OSD (Sichtprüfung). |
| V10 | 2026-12-08 | teilweise | `--dev-resize 900 --dev-pin`: Pin gesetzt, nach Fokusverlust `sichtbar = true, angepinnt = true`; Breite 900 DIP wird in `settings.json` gespeichert (`flyout.widthDip`), Seitenverhältnis 16:9 (900×506). Größenlogik für das Ziehen: `FlyoutSizingTests` (16:9, Mindest- und Höchstgröße). Der Pin steht nicht in `settings.json`, das Flyout startet also immer abgepinnt = aus. Nicht automatisiert prüfbar: Ziehen an der Ecke mit der Maus. |
| V11 | 2026-12-08 | bestanden | `tools/verify-discovery.ps1`: 21 Prüfungen PASS; nach 11,0 s (Ziel 15 s) erscheinen die gerade sendenden Streams `cam1`, `cam2` je einmal ohne `video1_stream.m3u8`-Duplikate mit Vorschau, `cam1` als bereits eingerichtet markiert, Übernahme ohne Duplikate (`settings.json` geprüft). Zum Prüfzeitpunkt fand die Erkennung zwei sendende Streams (`cam1`, `cam2`). |
| V12 | 2026-12-08 | bestanden | `tools/verify-discovery.ps1` mit `https://example.com`: „Keine Streams gefunden.“, Hinweis auf Cookie-Banner/Login und manuelle Eingabe, Knopf „Manuell hinzufügen“; Abbrechen meldet „Erkennung abgebrochen.“ nach 7 ms. |
| V13 | 2026-12-08 | teilweise | Kaputte `settings.json` beim Start: Warnung im Log („Die Konfigurationsdatei … ist ungültig“), SHA-256 der Datei vor und nach dem Lauf identisch; `tools/verify-cameras.ps1` prüft zusätzlich, dass der Kameradialog mit Hinweis gesperrt ist (Hinzufügen/Speichern deaktiviert). Nicht automatisiert prüfbar: die Tray-Benachrichtigung selbst (Windows-Toast) und der Menüpunkt „Konfiguration neu laden“ (Klick im Tray-Menü). |
| V14 | 2026-12-08 | teilweise | `appearance.test.mjs` (4 Fälle: Standard, Looks, ausgeschaltete Effekte, unbekannter Look) und `SettingsStoreTests` (Speichern/Laden der Darstellung); Standardwerte in `settings.json` nach dem Start sichtbar (`colorLook: original`, alle Effekte an). Nicht automatisiert prüfbar: Klick im Untermenü „Darstellung“ im Tray-Menü und Ansehen des Schwarz-Weiß-Looks. |
| V15 | 2026-12-08 | teilweise | Zweite Instanz `CCTVTray.exe` beendet sich mit Exit-Code 0; die erste loggt `Einzelinstanz: show received` und `Flyout shown at …`. Nicht automatisiert prüfbar: der Hotkey `Strg+Alt+K` aus einem anderen Programm (Tastatureingaben an fremde Fenster werden nicht gesendet); Registrierung loggt `Hotkey Ctrl+Alt+K registriert`. |
| V16 | 2026-12-08 | teilweise | Ein Hilfsskript belegte `Strg+Alt+K` per `RegisterHotKey`; die App startete normal und loggte `Hotkey Ctrl+Alt+K konnte nicht registriert werden (Fehler 1409)`. Die einmalige Benachrichtigung „Hotkey belegt“ ist im Code (`App.xaml.cs`) vorhanden, aber nicht automatisiert beobachtbar (Windows-Toast). |
| V17 | 2026-12-08 | teilweise | `FlyoutPlacementTests` decken Taskleiste unten/oben/links/rechts, mehrere Monitore und DPI ab; im Lauf liegt das Flyout in der Ecke `BottomRight` über der Taskleiste (Arbeitsfläche 1152 von 1200 px). Nicht automatisiert prüfbar: Taskleiste oben anheften und 150-%-Monitor (würde die Windows-Einstellungen des Rechners ändern). |
| V18 | 2026-12-08 | teilweise | `--dev-autostart-on`: Registry-Wert `HKCU\…\Run\CCTV Tray` mit `… CCTVTray.exe --autostart`, Log `Autostart an`; `--dev-autostart-off` entfernt den Wert wieder (`IsEnabled=false`). Nicht automatisiert prüfbar: Abmelden und Anmelden. |
| V19 | 2026-12-08 | teilweise | Release `v0.1.0` auf GitHub (nicht Entwurf) mit `CCTVTray-win-Setup.exe` (77 MB), `RELEASES`, `CCTVTray-0.1.0-full.nupkg`, `CCTVTray-win-Portable.zip` und `releases.win.json`; Installation per `CCTVTray-win-Setup.exe --silent` nach `%LocalAppData%\CCTVTray` (Exit 0). Update-Test 0.1.0 → 0.1.1 mit dem installierten 0.1.0 und einer Test-`settings.json` mit 2 Kameras (`CCTVTRAY_HOME`, `lastUpdateCheckUtc` leer): Release `v0.1.1` ist auf GitHub veröffentlicht (Setup, Portable, full- und delta-nupkg, `RELEASES`, `releases.win.json`). Beim Start schreibt die App `Update 0.1.1 gefunden, Download startet` und nach 8 s `Update 0.1.1 heruntergeladen`. Anwenden mit `Update.exe apply --waitPid <pid> --package …\packages\CCTVTray-0.1.1-full.nupkg` (derselbe Aufruf wie `ApplyUpdatesAndRestart`): nach 5 s läuft `current\CCTVTray.exe` mit `ProductVersion` `0.1.1+2bdf798…` und liest `2 Kameras` aus dem Testordner. Die `settings.json` ist nach dem Update inhaltlich unverändert (beide Kameras mit gleicher ID, Name und URL, alle Einstellungen gleich; nur `lastUpdateCheckUtc` setzt die App selbst, daher gilt kein Datei-Hash-Vergleich). Anschließend `Update.exe uninstall --silent` (Installationsordner, Verknüpfungen und Registry-Schlüssel entfernt) und Testordner gelöscht. Nicht geprüft: der Klick auf die Benachrichtigung „Neu starten und aktualisieren“ (stattdessen der `apply`-Aufruf) und das manuelle „Nach Updates suchen“ im Tray-Menü (die Prüfung lief über die Startprüfung, derselbe `CheckAsync`-Pfad). |
| V20 | 2026-12-08 | bestanden | `tools/measure.ps1 -OpenSeconds 60`, 4 Kameras im 2×2-Raster: CPU im Mittel 0,4 % (max. 0,4 %) aller Kerne, Ziel < 15 % erreicht; Arbeitsspeicher offen 248 MB, geschlossen 89 MB; 4 × `live`. Nur 60-s-Läufe statt 10 min: Auf dem Messrechner wurde die App während längerer Läufe von außen beendet; Werte früherer Läufe siehe unten. |
| SC-008 | 2026-12-08 | bestanden | Siehe V19: Update von 0.1.0 auf 0.1.1 geladen (8 s) und angewendet (5 s), zusammen unter 1 Minute; die zwei Test-Kameras und alle Einstellungen blieben erhalten. |
| SC-006 | – | offen | Der 7-Tage-Dauertest läuft nach dem Release auf einer installierten Version (Autostart, Standby, Netzwerkwechsel). Zielwerte: Prozess läuft, Arbeitsspeicher < 300 MB, keine `Fatal`-Einträge im Log. |

Zusammenfassung: bestanden V3, V4, V11, V12, V20, SC-008; teilweise (automatisierter Teil bestanden) V1, V2, V5–V10, V13–V19;
offen SC-006 (nach dem Release). Keine Prüfung ist fehlgeschlagen.

## Leistungsmessung (SC-002, SC-003, T080)

Messung mit `powershell -ExecutionPolicy Bypass -File tools/measure.ps1` (Debug-Build, 16 logische Kerne,
WebView2 158). Vier Kameras (CC-Test-Streams, je zwei Mal) im 2×2-Raster, Flyout 640×360 angepinnt.
CPU = Summe CCTVTray und aller `msedgewebview2`-Nachfahren, bezogen auf alle Kerne; Arbeitsspeicher = privater
Arbeitssatz (Spalte „Arbeitsspeicher“ im Task-Manager) aller dieser Prozesse.

| Messung | vor der Härtung | nach der Härtung | Lauf für 0.1.0 | Ziel |
|---|---|---|---|---|
| CPU offen, Mittel (60 s) | 0,3–1,0 % | 0,6–1,1 % | 0,4 % | < 15 % |
| Arbeitsspeicher offen, max. | 448–511 MB | 342–378 MB | 248 MB | Richtwert ≈ 400 MB |
| Arbeitsspeicher geschlossen und eingefroren | 92–254 MB | 92–289 MB | 89 MB | < 300 MB |
| Proxy-Antworten 70–90 s nach Schließen | 0 | 0 | 0 | 0 |
| CPU 70–90 s nach Schließen | 0,00 % | 0,00–0,02 % | 0,00 % | < 1 % |

- Härtung: hls.js mit begrenztem Puffer (`backBufferLength` 10 s statt unbegrenzt, `maxMaxBufferLength` 20 s,
  `maxBufferSize` 20 MB) und ohne Worker je Kachel (`hls-setup.js`). Der Proxy puffert nicht (Antwort-Stream wird
  durchgereicht), dort war nichts zu ändern.
- Größte Prozesse offen: WebView2-Renderer 117–148 MB, WebView2-GPU 87–113 MB, CCTVTray (.NET/WPF) 85–89 MB.
  Allein WebView2-Grundlast und .NET-Host liegen damit bei rund 250 MB; < 300 MB mit vier laufenden Streams ist
  ohne Architekturänderung nicht erreichbar. Entscheidung CCTV-F0001 (O1): 300 MB gelten im geschlossenen
  Dauerbetrieb (SC-006); für vier offene Kameras gilt nur ein dokumentierter Richtwert von etwa 400 MB.
- Mit den 1080p-Referenzkameras (nur zwei sendeten, zwei lieferten 404) lag der Renderer bei 249 MB, gesamt 450 MB.

## Sicherheitsprüfung (Constitution Prinzip IV, T082)

| Bereich | Ergebnis | Befund |
|---|---|---|
| Whitelist (Proxy) | kein Befund | `StreamProxy` lässt nur GET/HEAD auf Hosts der Kameras zu (403 sonst); per Redirect erreichte Hosts kommen wie in `contracts/stream-proxy.md` vorgesehen dazu; https→http-Redirects folgt .NET nicht; Fehlerantworten verraten nur Kurzgründe. |
| Bridge-Source | behoben | `BridgeDispatcher` prüfte die Quelle nur per Präfix `https://app.cctv.invalid/`; jetzt vollständig über `WebViewHost.IsAppUri` (Schema, Host, Standard-Port). |
| Navigation | behoben | Monitor/Vorschau: Navigation, Frame-Navigation und neue Fenster außerhalb von `app.cctv.invalid` werden abgebrochen (kein Befund). Erkennung: zusätzlich werden Starts externer Protokolle (`mailto:`, App-Protokolle) jetzt abgelehnt (`LaunchingExternalUriScheme`). |
| Cookie-Trennung Discovery/Wiedergabe | kein Befund | Erkennung nutzt eigenen Benutzerdaten-Ordner `WebView2-discovery`, InPrivate und einen eigenen `HttpClient` mit eigenem `CookieContainer` je Lauf; Wiedergabe nutzt `%LocalAppData%\CCTV Tray\WebView2` und `HttpClient` je Kamera-Host im Proxy. Keine gemeinsame Cookie-Ablage. |
| CSP (`monitor.html`, `preview.html`) | behoben | `default-src 'self'` ohne `unsafe-inline`/`unsafe-eval`; ergänzt um `object-src 'none'; base-uri 'none'; form-action 'none'`. |

## Automatisierte Tests (Version 0.1.0)

- `dotnet build CctvTray.slnx -c Debug`: 0 Warnungen, 0 Fehler.
- `dotnet test CctvTray.slnx`: 291 bestanden, 0 fehlgeschlagen.
- `node --test "src/CctvTray.App/Web/tests/*.test.mjs"`: 110 bestanden, 0 fehlgeschlagen.
- `tools/verify-discovery.ps1` und `tools/verify-cameras.ps1`: alle Prüfungen bestanden.
