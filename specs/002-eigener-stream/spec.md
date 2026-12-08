# Feature Specification: Eigene Webcam im lokalen Netz streamen

**Feature Branch**: `main` (Spec-Verzeichnis `002-eigener-stream`)

**Created**: 2026-12-08

**Status**: Draft (Anforderungen per Grilling-Interview geklärt)

**Input**: User description: "Man soll mit der App auch Streams selbst machen können, z. B. im internen
Netzwerk, dass ich selbst meine Cam streamen kann und den Link an andere senden kann."

## Clarifications

### Session 2026-12-08

- Q: Was wird gesendet? → A: Eine Webcam (eingebaut oder USB), aus der Geräteliste wählbar.
- Q: Wer öffnet den Link? → A: Nur CCTV Tray. Der Link ist eine reine HLS-Adresse (`…/index.m3u8`), keine Webseite.
- Q: Reichweite? → A: Nur das lokale Netz (LAN/WLAN), kein Internet-Tunnel.
- Q: Schutz? → A: Ein geheimer, zufälliger Token im Link; ohne gültigen Token gibt es 404. „Neuer Link“ macht alte Links ungültig.
- Q: Ton? → A: Optional über eine Mikrofon-Auswahl, standardmäßig aus.
- Q: Bedienung? → A: Tray-Menüpunkt „Meine Kamera streamen…“ mit Dialog; Live-Hinweis im Tray-Icon während des Sendens. Kein automatischer Start beim App-Start, keine eigene Kachel im Raster.

## User Scenarios & Testing *(mandatory)*

### User Story 1 – Webcam streamen und Link teilen (Priority: P1)

Der Nutzer öffnet über das Tray-Menü „Meine Kamera streamen…“, wählt seine Webcam und die Qualität,
klickt „Senden starten“ und kopiert den angezeigten Link. Er schickt ihn einem Mitbewohner, der ihn
in seinem CCTV Tray als Kamera hinzufügt und das Bild im Raster sieht.

**Why this priority**: Das ist der Kern des Features.

**Independent Test**: Auf Rechner A senden, den Link auf Rechner B (oder auf A selbst) in CCTV Tray als
Kamera hinzufügen; die Kachel zeigt das Webcam-Bild innerhalb von 10 s.

**Acceptance Scenarios**:

1. **Given** die App läuft und eine Webcam ist angeschlossen, **When** der Nutzer „Meine Kamera streamen…“ wählt, **Then** öffnet sich ein Dialog mit Webcam-Auswahl, Mikrofon-Auswahl (Standard „Kein Ton“), Qualität (480p / 720p (Standard) / 1080p), Vorschau, Knopf „Senden starten“ und dem Link-Feld.
2. **Given** der Dialog ist offen, **When** der Nutzer „Senden starten“ klickt, **Then** beginnt die Übertragung innerhalb von 5 s. Das Link-Feld zeigt `http://<LAN-IP>:<Port>/live/<Token>/index.m3u8`, und der Knopf „Link kopieren“ legt ihn in die Zwischenablage.
3. **Given** der Stream läuft, **When** jemand im selben Netz den Link in CCTV Tray als Kamera hinzufügt, **Then** zeigt die Kachel das Webcam-Bild mit höchstens 10 s Verzögerung.
4. **Given** der Stream läuft, **When** jemand eine Adresse mit falschem oder fehlendem Token aufruft, **Then** antwortet die App mit 404, ohne den richtigen Token preiszugeben.
5. **Given** der Stream läuft, **When** der Nutzer „Senden stoppen“ klickt oder die App beendet, **Then** endet die Übertragung, die Webcam wird freigegeben und der Port geschlossen.
6. **Given** der Nutzer klickt „Neuer Link“, **Then** entsteht ein neuer Token. Der alte Link liefert ab sofort 404, laufende Zuschauer mit altem Link verlieren das Bild.

---

### User Story 2 – Sehen, dass gesendet wird (Priority: P1)

Der Nutzer soll nie unbemerkt senden.

**Independent Test**: Stream starten und prüfen, dass Tray-Icon und Tooltip den Sendezustand zeigen; Stream stoppen und prüfen, dass beides verschwindet.

**Acceptance Scenarios**:

1. **Given** der Stream läuft, **Then** zeigt das Tray-Icon einen roten Punkt (eigene Icon-Variante) und der Tooltip `CCTV Tray – Sendet (n Zuschauer)`.
2. **Given** der Stream läuft, **Then** steht im Tray-Menü statt „Meine Kamera streamen…“ der Eintrag „Senden stoppen“ (fett, rot markiert) sowie „Stream-Link kopieren“.
3. **Given** der Stream endet (Stopp, Fehler, App-Ende), **Then** verschwinden roter Punkt und Hinweis sofort.
4. **Given** die Zahl der Zuschauer ändert sich, **Then** ist der Tooltip spätestens nach 15 s aktuell (Zuschauer = verschiedene IP-Adressen, die in den letzten 15 s die Playlist abgerufen haben).

---

### User Story 3 – Fehlerfälle ohne Absturz (Priority: P2)

**Acceptance Scenarios**:

1. **Given** keine Webcam ist angeschlossen, **When** der Dialog öffnet, **Then** steht dort „Keine Kamera gefunden“, und „Senden starten“ ist deaktiviert.
2. **Given** die Webcam ist von einem anderen Programm belegt oder wird während des Sendens abgezogen, **Then** stoppt der Stream mit einer verständlichen Meldung (Dialog bzw. Tray-Benachrichtigung). Die App läuft weiter.
3. **Given** der eingestellte Port ist belegt, **Then** meldet der Dialog „Port n ist belegt“ und bietet an, den nächsten freien Port zu verwenden.
4. **Given** Windows fragt beim ersten Senden nach der Firewall-Freigabe, **Then** erklärt der Dialog vorher in einem Satz, dass die Freigabe für **private** Netze nötig ist, damit andere zuschauen können.

### Edge Cases

- Mehrere Netzwerkkarten: Der Dialog zeigt die bevorzugte private IPv4-Adresse (WLAN/Ethernet mit Gateway) und bietet die übrigen in einer Auswahl an.
- Rechner geht in den Standby: Der Stream wird beendet und nicht automatisch neu gestartet.
- Zuschauer ist dieselbe CCTV-Tray-Instanz: funktioniert (Adresse auf eigene IP), zählt als Zuschauer.
- Kein privates Netz (z. B. öffentliches WLAN): Hinweis im Dialog, dass andere Geräte wegen der Firewall wahrscheinlich nicht zugreifen können.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-101**: Das Tray-Menü MUSS den Eintrag „Meine Kamera streamen…“ haben. Er öffnet den Stream-Dialog (Einzelfenster, Retro-Theme).
- **FR-102**: Der Dialog MUSS alle Videoeingabegeräte (Webcams) auflisten, dazu die Audioeingabegeräte mit der Vorauswahl „Kein Ton“, sowie die Qualität 480p / 720p / 1080p (Standard 720p, 15 fps). Die Auswahl wird gespeichert.
- **FR-103**: Beim Senden MUSS die App die Webcam als H.264-HLS-Live-Stream (Segmente ≤ 2 s, Playlist mit höchstens 6 Segmenten, alte Segmente werden gelöscht) über HTTP im lokalen Netz bereitstellen, unter `/live/<Token>/index.m3u8`.
- **FR-104**: Der Token MUSS zufällig sein (≥ 128 Bit, Base64url), gespeichert werden (der Link bleibt über Neustarts gleich) und per „Neuer Link“ ersetzt werden können.
- **FR-105**: Anfragen ohne gültigen Token, auf andere Pfade oder mit anderen Methoden als GET/HEAD MÜSSEN mit 404 bzw. 405 beantwortet werden. Ein Verzeichnislisting gibt es nicht.
- **FR-106**: Der HTTP-Port MUSS einstellbar sein (Standard 47110). Er wird nur geöffnet, solange gesendet wird.
- **FR-107**: Der Dialog MUSS den Link mit der LAN-Adresse anzeigen und „Link kopieren“ anbieten; das Tray-Menü MUSS während des Sendens „Stream-Link kopieren“ anbieten.
- **FR-108**: Während des Sendens MÜSSEN das Tray-Icon (roter Punkt) und der Tooltip (`Sendet (n Zuschauer)`) den Zustand zeigen. Das Menü bietet „Senden stoppen“.
- **FR-109**: Fällt der Encoder aus (Kamera abgezogen, belegt, Absturz), MUSS der Stream sauber enden, mit Meldung und Log-Eintrag. Der Port wird geschlossen.
- **FR-110**: Beim Beenden der App, bei Standby und bei „Senden stoppen“ MÜSSEN Encoder-Prozess, Kamera und Port innerhalb von 3 s freigegeben werden.
- **FR-111**: Ein Mikrofon wird nur verwendet, wenn der Nutzer es ausdrücklich auswählt.
- **FR-112**: Die App MUSS ohne zusätzliche Installation senden können. Alle nötigen Komponenten liefert der Installer mit.

### Key Entities

- **StreamSettings** (persistiert in `settings.json`, Abschnitt `stream`): `videoDevice` (Name), `audioDevice` (Name oder `null`), `quality` (`480p|720p|1080p`), `port` (1024–65535, Standard 47110), `token` (Base64url, ≥ 22 Zeichen), `bindAddress` (bevorzugte IPv4 oder `null` = automatisch).
- **StreamSession** (Laufzeit): Zustand `Stopped|Starting|Live|Stopping|Failed`, Startzeit, Zuschauerzahl, Fehlergrund.

## Success Criteria *(mandatory)*

- **SC-101**: Vom Klick auf „Senden starten“ bis zum ersten abrufbaren Segment vergehen ≤ 5 s.
- **SC-102**: Ein Zuschauer in CCTV Tray sieht das Bild mit ≤ 10 s Verzögerung, flüssig bei 720p/15 fps im WLAN.
- **SC-103**: Beim Senden mit 720p liegt die CPU-Last des Encoders auf einem aktuellen Mittelklasse-Rechner unter 15 % (Hardware- bzw. Media-Foundation-Encoder).
- **SC-104**: Nach dem Stopp ist der Port innerhalb von 3 s geschlossen, und die Webcam ist für andere Programme frei.
- **SC-105**: Ohne gültigen Token ist der Stream nicht abrufbar: 100 % der Anfragen mit falschem Token erhalten 404.

## Assumptions

- Zuschauer brauchen CCTV Tray; Browser-Wiedergabe ist nicht Teil dieses Features.
- HTTP ohne TLS im LAN ist akzeptabel; der Token schützt vor zufälligem Zugriff, nicht vor Mitlesen im Netz.
- Eine Webcam zur gleichen Zeit; Bildschirmübertragung und RTSP-Weiterleitung sind nicht Teil dieses Features.
- Die Firewall-Freigabe für private Netze erteilt der Nutzer einmalig über den Windows-Dialog.
