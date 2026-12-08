# Validierung (quickstart.md)

Ergebnisse der Prüfszenarien aus `quickstart.md`. „Automatisiert“ heißt: per Debug-Argument gestartet und im Log
nachgewiesen; „nicht prüfbar“ heißt: braucht einen Menschen oder Eingriffe am Rechner.

| Szenario | Datum | Ergebnis | Nachweis |
|---|---|---|---|
| V1 | 2026-12-08 | bestanden (automatisiert) | `--show` mit 5 Kameras (`CCTVTRAY_HOME`): Flyout unten rechts 640×360, `tile.state … live` für die sendenden Kameras, `nosignal` für `cam9`; Raster 3×3 mit 5 Kacheln, OSD und `● REC` im Screenshot (`--dev-monitor`, CC-Streams). Echter Tray-Klick und Ansehen nicht geprüft. |
| V2 | 2026-12-08 | teilweise | Fokusverlust schließt das Flyout, Streams laufen im Nachlauf weiter (CCTV-0008, `--dev-toggle-test`); „Bild sofort da“ nicht durch Ansehen geprüft. |
| V3 | 2026-12-08 | bestanden (automatisiert) | `tools/measure.ps1`: 70–90 s nach dem Schließen 0 Proxy-Antworten (keine Video-Bytes), CPU aller App-Prozesse 0,00–0,02 %; `streams.stop` 60 s nach dem Schließen, danach `TrySuspendAsync: eingefroren`. |
| V20 | 2026-12-08 | bestanden (automatisiert) | `tools/measure.ps1`, 4 Kameras im 2×2-Raster: CPU im Mittel 0,6–1,1 % (max. 1,5 %) aller Kerne, Ziel < 15 % erreicht; Arbeitsspeicher geschlossen 92–289 MB (Ziel < 300 MB erreicht), offen 342–378 MB (Richtwert ≈ 400 MB, Entscheidung CCTV-F0001). Nur 60-s-Läufe statt 5 min: Auf dem Messrechner wurde die App während längerer Läufe von außen über das Tray beendet. Details unten. |

## Leistungsmessung (SC-002, SC-003, T080)

Messung mit `powershell -ExecutionPolicy Bypass -File tools/measure.ps1` (Debug-Build, 16 logische Kerne,
WebView2 158). Vier Kameras (CC-Test-Streams, je zwei Mal) im 2×2-Raster, Flyout 640×360 angepinnt.
CPU = Summe CCTVTray und aller `msedgewebview2`-Nachfahren, bezogen auf alle Kerne; Arbeitsspeicher = privater
Arbeitssatz (Spalte „Arbeitsspeicher“ im Task-Manager) aller dieser Prozesse.

| Messung | vor der Härtung | nach der Härtung | Ziel |
|---|---|---|---|
| CPU offen, Mittel (60 s) | 0,3–1,0 % | 0,6–1,1 % | < 15 % |
| Arbeitsspeicher offen, max. | 448–511 MB | 342–378 MB | Richtwert ≈ 400 MB |
| Arbeitsspeicher geschlossen und eingefroren | 92–254 MB | 92–289 MB | < 300 MB |
| Proxy-Antworten 70–90 s nach Schließen | 0 | 0 | 0 |
| CPU 70–90 s nach Schließen | 0,00 % | 0,00–0,02 % | < 1 % |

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
| V4 | 2026-12-08 | bestanden (automatisiert) | `cam9`: `tile.state … state=nosignal reason=http 404`, Log „retry in 30 s“, App läuft weiter. |
| V5 | 2026-12-08 | teilweise | Netzwerk nicht getrennt; `--dev-resume` simuliert das Ende: Log `network.resume`, Kacheln ohne Signal verbinden sofort neu (`connecting`). |
| V13 (FR-035) | 2026-12-08 | bestanden (automatisiert) | Kaputte `settings.json` beim Start: Warnung im Log, Tray-Benachrichtigung „Konfiguration ungültig“, SHA-256 der Datei unverändert. „Konfiguration neu laden“ gibt es noch nicht. |
