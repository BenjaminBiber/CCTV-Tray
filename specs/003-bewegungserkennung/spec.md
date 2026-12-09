# Feature Specification: Bewegungserkennung

**Feature Branch**: `main` (Spec-Verzeichnis `003-bewegungserkennung`)

**Created**: 2026-12-08

**Status**: Draft (Anforderungen per Grilling-Interview geklärt)

**Input**: User description: "Kann man noch einbauen, dass Bewegungen erkannt werden? Z. B. wenn sich bei Weidezaun ne Ziege bewegt."

## Clarifications

### Session 2026-12-08

- Q: Reaktion auf Bewegung? → A: Kachel markieren (roter Rahmen, „MOTION“ im OSD) und automatisch auf die Kamera umschalten. Keine Windows-Benachrichtigung, kein automatischer Snapshot außerhalb der Ereignisliste.
- Q: Wann wird gesucht? → A: Nur für Kameras, bei denen der Nutzer „Bewegung erkennen“ einschaltet. Diese laufen auch bei geschlossenem Monitor im Hintergrund weiter.
- Q: Einstellbarkeit? → A: Pro Kamera eine Empfindlichkeit (Niedrig–Hoch) und Zonen, die ignoriert werden (Bäume, eingeblendete Uhrzeit, Straße).
- Q: Verlauf? → A: Fenster „Bewegungen“ mit Zeit, Kamera und Vorschaubild. Aufbewahrung 7 Tage, höchstens etwa 500 MB.
- Q: Monitor zu, Bewegung erkannt? → A: Der Monitor springt auf und zeigt die Kamera in der Einzelansicht.
- Q: Nach dem Umschalten? → A: Nach 30 s ohne Bewegung zurück zum vorherigen Zustand (Raster bzw. Monitor wieder zu). Bewegt sich eine andere überwachte Kamera, wechselt die Ansicht dorthin.
- Q: Vorrang? → A: Hat der Nutzer in den letzten 60 s selbst etwas bedient, wird nicht umgeschaltet, nur markiert.

### Session 2026-12-09

- Q: Was zeigt die Vollbild-Ansicht? → A: Einen kurzen Videoclip pro Ereignis (ab jetzt aufgezeichnet), nicht nur das Standbild.
- Q: Bedienung im Vollbild? → A: Pfeiltasten vor/zurück, erkannter Bereich rot umrahmt (umschaltbar), Löschen und Speichern. Kein OSD mit Infos.
- Q: Wo öffnet sie sich? → A: Per Doppelklick im Fenster „Bewegungen“ (ersetzt das Öffnen in der Windows-Bildanzeige), auf dem Monitor dieses Fensters.

## User Scenarios & Testing *(mandatory)*

### User Story 1 – Bewegung sehen (Priority: P1)

Der Nutzer schaltet bei der Kamera „Weide“ „Bewegung erkennen“ ein. Läuft eine Ziege durchs Bild,
bekommt die Kachel einen roten Rahmen und ein blinkendes `MOTION` im OSD, und die Ansicht springt
in die Einzelansicht dieser Kamera.

**Independent Test**: Mit einem synthetischen Teststream (ruhiges Bild, dann ein bewegtes Rechteck) als Kamera mit eingeschalteter Erkennung prüfen, dass Markierung und Umschalten erfolgen und dass ohne Bewegung nichts passiert.

**Acceptance Scenarios**:

1. **Given** eine Kamera mit eingeschalteter Erkennung ist im Raster zu sehen, **When** sich ein Objekt bewegt, **Then** zeigt die Kachel binnen 3 s nach Eintreffen des Segments einen roten Rahmen und `MOTION`. Beides verschwindet 5 s nach Ende der Bewegung.
2. **Given** das Raster ist offen und der Nutzer hat 60 s nichts bedient, **When** auf einer überwachten Kamera Bewegung beginnt, **Then** wechselt die Ansicht in die Einzelansicht dieser Kamera.
3. **Given** die Ansicht ist automatisch umgeschaltet, **When** 30 s lang keine Bewegung mehr erkannt wird, **Then** kehrt sie in den vorherigen Zustand zurück.
4. **Given** die Ansicht ist automatisch umgeschaltet (mindestens 5 s auf dieser Kamera), **When** auf einer anderen überwachten Kamera Bewegung beginnt, **Then** wechselt sie zu dieser Kamera.
5. **Given** der Nutzer hat in den letzten 60 s geklickt, getippt oder das Kontextmenü benutzt, **When** Bewegung beginnt, **Then** wird nur markiert, nicht umgeschaltet.
6. **Given** eine Kamera ohne eingeschaltete Erkennung, **Then** wird dort nie markiert oder umgeschaltet.

---

### User Story 2 – Monitor springt bei Bewegung auf (Priority: P1)

**Acceptance Scenarios**:

1. **Given** der Monitor ist geschlossen und eine überwachte Kamera läuft im Hintergrund, **When** Bewegung beginnt, **Then** öffnet sich das Flyout ohne den Fokus zu stehlen (kein Wechsel des aktiven Fensters) in der Einzelansicht dieser Kamera.
2. **Given** das Flyout wurde automatisch geöffnet und der Nutzer hat es nicht bedient oder angeheftet, **When** 30 s keine Bewegung erkannt wird, **Then** schließt es sich wieder.
3. **Given** eine Vollbild-Anwendung läuft (Spiel, Präsentation, Video im Vollbild) oder „Nicht stören“ ist aktiv, **When** Bewegung beginnt, **Then** öffnet sich das Flyout nicht. Das Ereignis landet trotzdem in der Liste.
4. **Given** das Flyout hat sich nach Ruhe automatisch geschlossen, **When** dieselbe Kamera innerhalb von 2 min erneut Bewegung meldet, **Then** öffnet es sich nicht erneut (Abklingzeit). Markierung und Ereignis gibt es trotzdem.
5. **Given** die Einstellungen „Bei Bewegung Monitor öffnen“ bzw. „Bei Bewegung auf Kamera umschalten“ sind aus, **Then** unterbleibt das jeweilige Verhalten.

---

### User Story 3 – Erkennung einstellen (Priority: P2)

**Acceptance Scenarios**:

1. **Given** der Kameradialog ist offen, **Then** gibt es den Abschnitt „Bewegung“ mit „Bewegung erkennen“ (Standard aus), dem Regler „Empfindlichkeit“ (Niedrig–Hoch, 1–10, Standard 5) und dem Knopf „Zonen bearbeiten…“.
2. **Given** „Zonen bearbeiten…“, **Then** öffnet sich ein Fenster mit einem aktuellen Standbild der Kamera. Dort zieht der Nutzer bis zu 8 Rechtecke auf, die ignoriert werden. Er kann sie verschieben, in der Größe ändern und löschen.
3. **Given** Bewegung nur innerhalb einer Ignorier-Zone, **Then** wird keine Bewegung gemeldet.
4. **Given** mehr als 4 Kameras haben „Bewegung erkennen“ an, **Then** weist der Dialog auf die höhere Netz- und CPU-Last hin, ohne das Einschalten zu verhindern.
5. **Given** im Tray-Menü wird „Bewegungserkennung“ abgehakt, **Then** pausiert die Erkennung für alle Kameras, und Hintergrund-Streams enden.

---

### User Story 4 – Verlauf ansehen (Priority: P2)

**Acceptance Scenarios**:

1. **Given** Bewegungen wurden erkannt, **When** der Nutzer im Tray-Menü „Bewegungen…“ wählt, **Then** zeigt ein Fenster die Ereignisse, neueste zuerst. Jedes Ereignis zeigt Vorschaubild, Kamera, Datum/Uhrzeit und Dauer und ist nach Kamera filterbar.
2. **Given** ein Ereignis, **When** der Nutzer doppelklickt, **Then** öffnet sich das Bild in der Standard-Bildanzeige; „Kamera anzeigen“ öffnet den Monitor in der Einzelansicht der Kamera.
3. **Given** Ereignisse sind älter als 7 Tage oder der Ordner überschreitet 500 MB, **Then** löscht die App die ältesten Ereignisse samt Bildern (beim Start und stündlich).
4. **Given** „Alle löschen“ mit Bestätigung, **Then** sind Liste und Bilder leer.

### User Story 5 – Bewegung im Vollbild ansehen (Priority: P2)

**Acceptance Scenarios**:

1. **Given** ein Ereignis im Fenster „Bewegungen“, **When** der Nutzer doppelklickt oder Enter drückt, **Then** öffnet sich eine Vollbild-Ansicht auf dem Monitor dieses Fensters und spielt den Clip des Ereignisses ab (ohne Ton, in Schleife).
2. **Given** die Vollbild-Ansicht, **When** der Nutzer ← oder → drückt, **Then** wechselt sie zum vorherigen bzw. nächsten Ereignis in der Reihenfolge und mit dem Kamerafilter der Liste. Esc schließt die Ansicht, Leertaste pausiert.
3. **Given** der Rahmen ist eingeschaltet (Standard, Taste B), **Then** umrahmt ein rotes Rechteck den erkannten Bereich, passend zur Abspielposition (±0,5 s).
4. **Given** Entf und Bestätigung, **Then** wird das Ereignis samt Clip und Bildern gelöscht und die Ansicht zeigt das nächste Ereignis bzw. schließt sich, wenn keins übrig ist.
5. **Given** S, **Then** fragt ein Speichern-Dialog nach Ordner und Name und legt Clip (MP4) und Standbild (JPEG) dort ab.
6. **Given** ein Ereignis ohne Clip (älter als diese Funktion oder Aufzeichnung fehlgeschlagen), **Then** zeigt die Ansicht das Standbild.

### Edge Cases

- Lichtwechsel (Wolke, Tag/Nacht, IR-Umschaltung, Belichtungsregelung): Ändert sich mehr als 60 % des Bildes gleichzeitig, ist das keine Bewegung. Das Hintergrundmodell wird neu aufgebaut.
- Rauschen bei Nacht und Wind in Gras/Bäumen: Glättung und Mindestfläche je Empfindlichkeit; Zonen für feste Störquellen.
- Dichter Schnee oder Regen: Flocken zählen nur, wenn derselbe Fleck über mehrere Bilder überlappt; erkennt die
  Analyse viele kleine Flecken gleichzeitig (Niederschlag), gilt vorübergehend eine Mindestfläche von 0,5 %, sehr
  kleine Objekte werden dann übersehen.
- Kamera offline: Erkennung pausiert, Wiederanlauf mit Backoff wie bei der Wiedergabe. Ein Ausfall erzeugt kein Bewegungsereignis.
- Neustart des Streams oder Sprung im Bild (Segment fehlt): Hintergrundmodell neu aufbauen, 3 s ohne Meldung.
- Mehrere Kameras gleichzeitig: Alle werden markiert; umgeschaltet wird zur zuletzt begonnenen Bewegung, mit mindestens 5 s Verweildauer.
- Standby: Erkennung stoppt und startet nach dem Aufwachen neu.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-201**: Jede Kamera MUSS die Einstellung „Bewegung erkennen“ haben (Standard aus), dazu die Empfindlichkeit 1–10 (Standard 5) und bis zu 8 Ignorier-Zonen (Rechtecke in relativen Koordinaten).
- **FR-202**: Für Kameras mit eingeschalteter Erkennung MUSS die App den Stream auch bei geschlossenem Monitor lesen und analysieren: niedrigste angebotene Variante, Analyse mit höchstens 2 Bildern pro Sekunde in geringer Auflösung (320×180), Dekodierung per Prozessor (Hardware-Dekodierung belegte mehr als das Doppelte des Speicherziels aus SC-203).
- **FR-203**: Die Erkennung MUSS Lichtwechsel, Bildrauschen und Ignorier-Zonen berücksichtigen (siehe Edge Cases) und Bewegung erst melden, wenn sie in mindestens 2 aufeinanderfolgenden Analysebildern auftritt.
- **FR-204**: Bei Bewegung MUSS die Kachel einen roten Rahmen und ein blinkendes OSD-`MOTION` zeigen, bis 5 s nach Ende der Bewegung.
- **FR-205**: Ist der Monitor offen und hat der Nutzer 60 s nichts bedient, MUSS die Ansicht auf die Kamera mit Bewegung umschalten. Nach 30 s Ruhe kehrt sie in den vorherigen Zustand zurück; Wechselregeln laut US1.
- **FR-206**: Ist der Monitor zu, MUSS er sich bei Bewegung ohne Fokuswechsel in der Einzelansicht öffnen und nach 30 s Ruhe wieder schließen, sofern der Nutzer ihn nicht bedient oder angeheftet hat. Abklingzeit, Vollbild- und „Nicht stören“-Sperre laut US2.
- **FR-207**: Die Einstellungen MÜSSEN „Bei Bewegung Monitor öffnen“ und „Bei Bewegung auf Kamera umschalten“ (beide Standard an) enthalten; das Tray-Menü MUSS „Bewegungserkennung“ als globalen Schalter haben.
- **FR-208**: Jede erkannte Bewegung MUSS als Ereignis gespeichert werden: Kamera, Beginn, Ende, Stärke, Bild in voller Auflösung als JPEG vom Beginn der Bewegung und ein Vorschaubild.
- **FR-209**: Das Fenster „Bewegungen…“ MUSS die Ereignisse laut US4 anzeigen. Ereignisse älter als 7 Tage bzw. über 500 MB werden automatisch gelöscht; beide Werte stehen in den Einstellungen.
- **FR-210**: Bilder von Bewegungsereignissen MÜSSEN das Rohbild ohne Effekte zeigen (Constitution I).
- **FR-211**: Fehler in der Erkennung einer Kamera dürfen weder die App noch andere Kameras beeinträchtigen (Constitution III).
- **FR-212**: Zu jedem Ereignis MUSS ein Videoclip gespeichert werden: ab etwa 5 s vor Beginn der Bewegung bis zum Ende des Ereignisses (5 s nach der letzten Bewegung), höchstens 60 s, als MP4 ohne Ton, ohne Neukodierung aus den bereits geladenen Segmenten. Dazu kommt die Spur des erkannten Bereichs (Zeit → Rechteck). Clips zählen zur Aufbewahrungsgrenze (7 Tage, 500 MB).
- **FR-213**: Das Fenster „Bewegungen“ MUSS eine Vollbild-Ansicht laut US5 haben; Ereignisse mit Clip sind in der Liste erkennbar (Symbol und Clip-Länge).

### Key Entities

- **CameraMotionSettings** (pro Kamera in `settings.json`, `cameras[].motion`): `enabled`, `sensitivity` (1–10), `ignoreZones[]` (`x`, `y`, `width`, `height` jeweils 0–1).
- **MotionSettings** (global, `motion`): `enabled` (Standard an), `autoOpen` (an), `autoSwitch` (an), `quietSeconds` (30), `interactionGraceSeconds` (60), `reopenCooldownSeconds` (120), `retentionDays` (7), `maxStorageMb` (500).
- **MotionEvent**: `id`, `cameraId`, `cameraName`, `startUtc`, `endUtc`, `peak` (Anteil geänderter Fläche), `imageFile`, `thumbFile`, `clipFile`, `trackFile`, `clipDurationMs` (FR-212).

## Success Criteria *(mandatory)*

- **SC-201**: Mit den synthetischen Prüfclips meldet die Erkennung bei Standard-Empfindlichkeit 100 % der Clips mit bewegtem Objekt (≥ 1 % Bildfläche) und 0 Ereignisse bei ruhigem Bild mit Rauschen, bei einer Helligkeitsrampe und bei Bewegung nur in einer Ignorier-Zone.
- **SC-202**: Vom Eintreffen eines Segments mit Bewegung bis zur Markierung der Kachel vergehen ≤ 3 s.
- **SC-203**: Eine überwachte 1080p/15-fps-Kamera im Hintergrund verursacht im Mittel ≤ 5 % CPU (Mittelklasse-Rechner, Software-Dekodierung) und ≤ 80 MB zusätzlichen Arbeitsspeicher.
- **SC-204**: Das automatische Öffnen ändert nie das aktive Vordergrundfenster.
- **SC-205**: Der Ereignisordner überschreitet nach der Aufräumrunde nie 500 MB bzw. 7 Tage.

## Assumptions

- Erkennung heißt Bilddifferenz, keine Objekterkennung (KI). Eine Ziege, ein Mensch und ein Auto gelten gleichermaßen als Bewegung.
- Die HLS-Latenz der Quelle (oft 5–15 s) kommt zu SC-202 hinzu und ist nicht beeinflussbar.
- Das gebündelte ffmpeg aus specs/002 wird zum Dekodieren mitverwendet.
