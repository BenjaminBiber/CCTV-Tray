# Validierung (quickstart.md)

Ergebnisse der Prüfszenarien V21–V28 aus `quickstart.md` für das eigene Streaming, Stand 2026-12-08 (Debug-Build,
Windows 11, Encoder `h264_qsv`, LAN-Adresse über WLAN/Ethernet, Testquelle `testsrc2` statt Webcam). „Keine Webcam am Prüfrechner“ heißt: Der
automatisierte Lauf kann keine Webcam anschließen, abziehen oder belegen.

Bedeutung der Ergebnisse:

- **bestanden**: automatisiert geprüft, Nachweis in der Spalte „Nachweis“.
- **teilweise**: der automatisierbare Teil ist bestanden; der Rest ist „nicht automatisiert prüfbar“ (Grund dabei).
- **nicht automatisiert prüfbar**: braucht einen Menschen oder Hardware, die beim Lauf fehlt (Grund in der Zeile).
- **offen**: noch nicht geprüft.

Alle Läufe mit `CCTVTRAY_HOME=<temporärer Ordner>`; Build 0 Warnungen, `dotnet test` 486/486,
`node --test` 114/114.

| Szenario | Datum | Ergebnis | Nachweis |
|---|---|---|---|
| V21 | 2026-12-08 | teilweise | `tools/verify-stream-dialog.ps1`: Dialog öffnet, Mikrofon „Kein Ton“, Qualität 720p (Standard), Firewall-Hinweis sichtbar, „Senden starten“; Screenshot `artifacts/stream-dialog.png`. Nicht automatisiert prüfbar: Auswahl einer echten Webcam und Vorschaubild (keine Webcam am Prüfrechner). |
| V22 | 2026-12-08 | teilweise | `tools/verify-stream.ps1`: Playlist mit Segment 2,48 s nach Start-Anforderung (SC-101 ≤ 5 s), Segmente 2 s, ohne ENDLIST, Dekodierprobe fehlerfrei; `tools/verify-stream-dialog.ps1`: Link im Feld, HTTP 200 über LAN-Adresse. Nicht automatisiert prüfbar: Inhalt der Zwischenablage nach „Link kopieren“ (der Prüflauf liest die Zwischenablage nicht aus). |
| V23 | 2026-12-08 | bestanden | `tools/verify-stream-e2e.ps1`: A sendet auf der LAN-Adresse, B (eigenes `CCTVTRAY_HOME`, parallel) loggt `tile.state CAM 01 live` 2,63 s nach dem Start von B (SC-102 ≤ 10 s). Erstes Segment in A nach 2,41 s. |
| V24 | 2026-12-08 | bestanden | `tools/verify-stream.ps1` und `tools/verify-stream-e2e.ps1`: falscher Token → 404 (SC-105); Token steht nicht im Log des Senders. |
| V25 | 2026-12-08 | teilweise | `tools/verify-stream.ps1`: Stopp 0,95 s, Standby 0,21 s, App-Ende 0,17 s bis ffmpeg weg, Port frei, Ordner gelöscht (FR-110, SC-104); harter Abbruch beendet ffmpeg über das Job-Objekt. `tools/verify-stream-e2e.ps1`: B zeigt nach dem Stopp von A NO SIGNAL (`tile.state CAM 01 nosignal`). Nicht automatisiert prüfbar: Freigabe einer echten Webcam für andere Programme (keine Webcam am Prüfrechner). |
| V26 | 2026-12-08 | bestanden | `tools/verify-stream-dialog.ps1`: Rückfrage „Neuer Link“, alter Link 404, neuer Link 200, neuer Token in `settings.json`. |
| V27 | 2026-12-08 | teilweise | `tools/verify-stream-tray.ps1`: `tray stream state=live`, Tooltip `Sendet (0 Zuschauer)` → `Sendet (1 Zuschauer)` nach 1,9 s, Stopp und Ausfall setzen den Zustand zurück; Screenshot `artifacts/tray-live.png`. `tools/verify-stream-e2e.ps1`: Zuschauerverlauf in A `1 → 2 → 1` (Skript über 127.0.0.1 und B über LAN-Adresse, danach nur B). Nicht automatisiert prüfbar: Ansehen des roten Punkts und der Menüeinträge durch einen Menschen (nur Log und Screenshot). |
| V28 | 2026-12-08 | teilweise | `tools/verify-stream.ps1`: ffmpeg von außen beendet → Failed, Log `Sendung fehlgeschlagen`, Port frei, App läuft weiter (FR-109); `tools/verify-stream-tray.ps1`: Benachrichtigung `Sendung ausgefallen`; `tools/verify-stream-dialog.ps1`: „Port 47124 ist belegt“ mit „Freien Port verwenden“, Firewall-Hinweis. Nicht automatisiert prüfbar: „Keine Kamera gefunden“ und belegte bzw. abgezogene Webcam sowie die CPU-Last des Encoders mit echter Webcam (SC-103) – brauchen Webcam-Hardware; die Testquelle ist für die CPU-Messung nicht aussagekräftig. |

## Release 0.2.0

Stand 2026-12-08. Das Release v0.2.0 ist veröffentlicht (14:12 UTC), die Installer-Prüfung ist bestanden.

| Prüfung | Ergebnis | Nachweis |
|---|---|---|
| `release.yml`-Lauf Version 0.2.0 | rot, behoben | Lauf 48077053107: `dotnet publish` scheitert mit CS0757/CS0102 in `LoggerMessage.g.cs`, Ursache: SDK 10.0.404 auf dem Runner erzeugt im WPF-Hilfsprojekt (`*_wpftmp.csproj`) die `[LoggerMessage]`-Ausgabe doppelt; lokal mit 10.0.301 unsichtbar |
| Behebung | committet | `[LoggerMessage]` in `EncoderProbe`, `FfmpegProcess`, `StreamSessionService` durch Logger-Aufrufe ersetzt (c4e83e2); `dotnet publish -c Release -r win-x64 --self-contained` mit SDK 10.0.404 lokal grün, Build 0 Warnungen, `dotnet test` 486/486, `node --test` 119/119 |
| `release.yml`-Lauf nach dem Fix | grün | Lauf 48078223670 (`main`, 2 min 16 s) |
| Release v0.2.0 auf GitHub | bestanden | `gh release view v0.2.0`: Tag `v0.2.0`, kein Entwurf; Assets `CCTVTray-win-Setup.exe`, `RELEASES`, `releases.win.json`, `CCTVTray-0.2.0-full.nupkg`, `CCTVTray-0.2.0-delta.nupkg`, `CCTVTray-win-Portable.zip` |
| Installation | bestanden | Vorher keine Installation (`%LocalAppData%\CCTVTray` fehlte, kein Uninstall-Eintrag, kein Prozess). `CCTVTray-win-Setup.exe --silent` → Exit 0, Velopack-Log „Installation completed successfully“, Paket `CCTVTray` 0.2.0 |
| ffmpeg im Installer | bestanden | `current\Tools\ffmpeg\ffmpeg.exe` samt DLLs vorhanden; `ffmpeg -version` → `ffmpeg version n9.1-12-g79619c55e3-20261207`, Exit 0 |
| App-Start aus der Installation | bestanden | `current\CCTVTray.exe --show` mit eigenem `CCTVTRAY_HOME`: Prozess antwortet, Log enthält `CCTV Tray 0.2.0.0 startet`, `Tray-Icon erstellt`, `Flyout shown`, `Flyout-Seite bereit`, `Kein Update verfügbar` |
| Aufräumen | bestanden | App beendet, `Update.exe --uninstall --silent` → Exit 0; `%LocalAppData%\CCTVTray` entfernt, Desktop- und Startmenü-Verknüpfung sowie Uninstall-Eintrag weg, temporäre Ordner gelöscht |

Nicht geprüft: Streaming aus der installierten App (echte Webcam) und Auto-Update von 0.1.x auf 0.2.0 – nicht Teil dieser Abnahme.
