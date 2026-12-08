# Quickstart & Validierung: Eigene Webcam im lokalen Netz streamen

**Feature**: [spec.md](spec.md) | **Plan**: [plan.md](plan.md) | **Ergebnisse**: [checklists/validation.md](checklists/validation.md)

Die Szenarien V21–V28 setzen die Nummerierung aus `specs/001-cctv-tray/quickstart.md` (V1–V20) fort und
decken US1–US3 sowie SC-101–SC-105 ab.

## Voraussetzungen

- Windows 11 x64 (oder Windows 10 22H2), .NET SDK 10.0.x, Node.js ≥ 20 (JS-Tests)
- ffmpeg im Build: `powershell -File tools/fetch-ffmpeg.ps1`, danach `dotnet build CctvTray.slnx -c Debug`
- Ein aktiver Netzwerkadapter mit privater IPv4-Adresse und Gateway (für den Link mit LAN-Adresse)
- Für V21 (Webcam-Auswahl), V25 (Webcam frei) und V28 (Kamera belegt/abgezogen) zusätzlich eine echte Webcam;
  alle übrigen Szenarien laufen mit der Testquelle (`--dev-stream-testsrc`, ffmpeg `testsrc2`)
- Keine CCTV-Tray-Instanz läuft; jedes Prüfskript arbeitet mit eigenem `CCTVTRAY_HOME`

## Zwei Instanzen auf einem Rechner

Ist `CCTVTRAY_HOME` gesetzt, gilt die Einzelinstanz-Sperre (Mutex und Pipe) nur für diesen Ordner. So laufen
Instanz A (sendet) und Instanz B (Zuschauer) parallel. Ohne `CCTVTRAY_HOME` bleibt es bei einer Instanz je
Windows-Sitzung. Arbeitsordner einer laufenden Sendung tragen eine gesperrte Datei `.lock`; der Aufräumschritt
beim Start einer weiteren Instanz lässt sie stehen.

## Bauen und testen

```powershell
dotnet build CctvTray.slnx -c Debug
dotnet test CctvTray.slnx
node --test "src/CctvTray.App/Web/tests/*.test.mjs"
```

## Prüfskripte

| Skript | Szenarien |
|---|---|
| `tools/verify-stream.ps1` | V22, V24, V25, V28 (Encoder-Ausfall) |
| `tools/verify-stream-dialog.ps1` | V21, V22, V26, V28 (Port belegt, Firewall-Hinweis) |
| `tools/verify-stream-tray.ps1` | V27 |
| `tools/verify-stream-e2e.ps1` | V23, V24, V25 (Zuschauer sieht NO SIGNAL), V27 (Zuschauerzahl) |

Aufruf jeweils `powershell -ExecutionPolicy Bypass -File tools/<skript>.ps1`; Ergebnis PASS/FAIL je Prüfung,
Exit-Code 0 bei Erfolg.

## Szenarien

### V21 – Dialog „Meine Kamera streamen…“ (US1-1, FR-101, FR-102)

Tray-Menü → „Meine Kamera streamen…“.
**Erwartet**: Einzelfenster mit Webcam-Auswahl, Mikrofon „Kein Ton“ vorausgewählt, Qualität 480p / 720p
(Standard) / 1080p, Vorschau, „Senden starten“, Link-Feld, Firewall-Hinweis vor dem ersten Senden.

### V22 – Senden starten und Link teilen (US1-2, FR-103, FR-107, SC-101)

„Senden starten“ klicken.
**Erwartet**: Binnen 5 s ist die Playlist `http://<LAN-IP>:<Port>/live/<Token>/index.m3u8` mit mindestens einem
Segment abrufbar (Segmente 2 s, ohne `#EXT-X-ENDLIST`); das Link-Feld zeigt die LAN-Adresse, „Link kopieren“
legt den Link in die Zwischenablage.

### V23 – Zuschauer in CCTV Tray (US1-3, SC-102)

Instanz A sendet, Instanz B (eigenes `CCTVTRAY_HOME`) hat den Link von A (LAN-Adresse, nicht 127.0.0.1) als Kamera.
**Erwartet**: Die Kachel in B spielt binnen 10 s (Log `tile.state CAM 01 live`).

### V24 – Falscher Token (US1-4, FR-105, SC-105)

Playlist mit falschem oder fehlendem Token abrufen.
**Erwartet**: 404, der Antworttext enthält den richtigen Token nicht; der Token steht nicht im Log des Senders.

### V25 – Stoppen und App-Ende (US1-5, FR-110, SC-104)

„Senden stoppen“, Standby oder App beenden, während gesendet wird.
**Erwartet**: Binnen 3 s sind ffmpeg beendet, Port geschlossen und Arbeitsordner gelöscht; die Webcam ist für
andere Programme frei. Ein Zuschauer zeigt NO SIGNAL.

### V26 – Neuer Link (US1-6, FR-104)

„Neuer Link“ klicken und bestätigen.
**Erwartet**: Neuer Token in `settings.json` und im Link-Feld; der alte Link liefert 404, der neue 200.

### V27 – Sendehinweis im Tray (US2, FR-108)

Während des Sendens Tray-Icon, Tooltip und Menü ansehen; einen Zuschauer verbinden; Sendung beenden.
**Erwartet**: Roter Punkt am Icon, Tooltip `CCTV Tray – Sendet (n Zuschauer)`, Menü mit „Senden stoppen“ und
„Stream-Link kopieren“; die Zuschauerzahl ist binnen 15 s aktuell; nach dem Ende verschwinden die Hinweise.

### V28 – Fehlerfälle (US3, FR-109, SC-103)

Ohne Webcam den Dialog öffnen; Webcam belegt bzw. während des Sendens abziehen (ersatzweise ffmpeg beenden);
Port belegen; erstes Senden (Firewall); CPU-Last beim Senden mit 720p messen.
**Erwartet**: „Keine Kamera gefunden“ und „Senden starten“ deaktiviert; Sendung endet mit Meldung und Log-Eintrag,
die App läuft weiter, Port frei; „Port n ist belegt“ mit Angebot des nächsten freien Ports; Firewall-Hinweis für
private Netze; Encoder-CPU-Last unter 15 %.
