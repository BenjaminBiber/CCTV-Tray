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
