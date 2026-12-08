# Validierung (quickstart.md)

Ergebnisse der Prüfszenarien aus `quickstart.md`. „Automatisiert“ heißt: per Debug-Argument gestartet und im Log
nachgewiesen; „nicht prüfbar“ heißt: braucht einen Menschen oder Eingriffe am Rechner.

| Szenario | Datum | Ergebnis | Nachweis |
|---|---|---|---|
| V1 | 2026-12-08 | bestanden (automatisiert) | `--show` mit 5 Kameras (`CCTVTRAY_HOME`): Flyout unten rechts 640×360, `tile.state … live` für die sendenden Kameras, `nosignal` für `cam9`; Raster 3×3 mit 5 Kacheln, OSD und `● REC` im Screenshot (`--dev-monitor`, CC-Streams). Echter Tray-Klick und Ansehen nicht geprüft. |
| V2 | 2026-12-08 | teilweise | Fokusverlust schließt das Flyout, Streams laufen im Nachlauf weiter (CCTV-0008, `--dev-toggle-test`); „Bild sofort da“ nicht durch Ansehen geprüft. |
| V3 | 2026-12-08 | nicht prüfbar | Bandbreite/CPU im Task-Manager braucht einen Menschen. |
| V4 | 2026-12-08 | bestanden (automatisiert) | `cam9`: `tile.state … state=nosignal reason=http 404`, Log „retry in 30 s“, App läuft weiter. |
| V5 | 2026-12-08 | teilweise | Netzwerk nicht getrennt; `--dev-resume` simuliert das Ende: Log `network.resume`, Kacheln ohne Signal verbinden sofort neu (`connecting`). |
| V13 (FR-035) | 2026-12-08 | bestanden (automatisiert) | Kaputte `settings.json` beim Start: Warnung im Log, Tray-Benachrichtigung „Konfiguration ungültig“, SHA-256 der Datei unverändert. „Konfiguration neu laden“ gibt es noch nicht. |
