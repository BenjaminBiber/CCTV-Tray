# Feature Specification: CCTV Tray – Retro-Überwachungsmonitor für HLS-Webcams

**Feature Branch**: `main` (kein eigener Feature-Branch, auf Wunsch des Nutzers)

**Created**: 2026-12-08

**Status**: Draft (Anforderungen per Grilling-Interview geklärt)

**Input**: User description: "Windows-Tray-App im Stil einer Retro-Überwachungskamera-Anlage, um HLS-Streams
anzusehen. Standardmäßig unten rechts in der Ecke. Beispiel: https://www.weidezaun.info/info/webcam
(eingebettet: https://hofkamera.weidezaun.net, Streams `/hls/cam1..4/index.m3u8`)."

## Clarifications

### Session 2026-12-08

- Q: Was zeigt das Fenster? → A: Splitscreen-Raster aller Kameras; ein Klick vergrößert eine Kamera (Vollbild im Fenster), optionaler Sequencer.
- Q: Wie verhält sich das Fenster? → A: Tray-Flyout, öffnet per Klick aufs Tray-Icon und schließt bei Fokusverlust.
- Q: Kann man es offen halten? → A: Ja, über einen Pin-Knopf; angepinnt bleibt es offen und im Vordergrund.
- Q: Welche Retro-Elemente? → A: Alle: OSD, CRT-Effekte, Farb-Look, Signalverlust-Effekte.
- Q: Wie kommen Kameras in die App? → A: Einstellungsdialog (Name + Stream-URL) und Auto-Erkennung aus einer Webseiten-URL; gespeichert als von Hand editierbare Datei.
- Q: Wie funktioniert die Auto-Erkennung? → A: Die Seite wird unsichtbar vollständig geladen (inkl. eingebetteter Seiten und Skripte), und die angeforderten HLS-Playlists werden mitgeschnitten.
- Q: Streams bei geschlossenem Flyout? → A: 60 s Nachlauf, danach stoppen.
- Q: Rastergröße? → A: Dynamisch nach Kameraanzahl, Flyout in der Größe veränderbar.
- Q: Audio? → A: Standardmäßig stumm, nur in der Einzelansicht pro Kamera zuschaltbar.
- Q: Extras in v1? → A: Autostart, Sequencer, Snapshot, globaler Hotkey.
- Q: Auslieferung? → A: Installer mit Auto-Update aus GitHub Releases.
- Q: Standard-Farb-Look? → A: Originalfarben (nur CRT-Effekte); Schwarz-Weiß und Grünstich sind umschaltbar.
- Q: Offline-Kameras? → A: Die Kachel bleibt mit Schneerauschen und „NO SIGNAL“, Neuversuch alle 30 s.
- Q: App-Name? → A: „CCTV Tray“.
- Q: Mehrere Monitore? → A: Unten rechts auf dem Monitor mit dem Tray-Icon (Taskleiste).
- Q: Snapshot-Inhalt? → A: Reines Rohbild ohne Effekte und Einblendungen.
- Q: Standardwerte? → A: Hotkey Strg+Alt+K, Sequencer 10 s, Nachlauf 60 s, Neuversuch 30 s, Flyout 640×360, Doppelklick/Esc wechselt zwischen Einzelansicht und Raster.

## User Scenarios & Testing *(mandatory)*

### User Story 1 – Kameras im Retro-Raster ansehen (Priority: P1)

Der Nutzer klickt auf das Tray-Icon. Unten rechts über der Taskleiste klappt ein Monitor-Fenster
auf und zeigt alle eingerichteten Kameras live in einem Raster, im Look einer alten
Überwachungsanlage: Kameranummer und -name, Datum und Uhrzeit, blinkendes „● REC“, Scanlines und
leichte Bildschirmwölbung. Klickt er woanders hin, schließt sich das Fenster wieder.

**Why this priority**: Das ist der Kern der App. Ohne Live-Raster gibt es nichts zu sehen. Mit
einer fest hinterlegten Kameraliste ist diese Story allein schon ein brauchbares MVP.

**Independent Test**: Mit einer vorbereiteten Konfiguration, die die vier Beispiel-Streams
enthält, die App starten, aufs Tray-Icon klicken und prüfen, dass die Live-Bilder samt OSD und
CRT-Effekten unten rechts erscheinen.

**Acceptance Scenarios**:

1. **Given** die App läuft im Tray und 4 Kameras sind eingerichtet, **When** der Nutzer mit links aufs Tray-Icon klickt, **Then** öffnet sich das Flyout am unteren rechten Rand des Monitors mit dem Tray-Icon (über der Taskleiste) und zeigt ein 2×2-Raster mit Live-Bildern.
2. **Given** das Flyout ist offen und nicht angepinnt, **When** der Nutzer in ein anderes Fenster klickt, **Then** schließt sich das Flyout.
3. **Given** das Flyout ist offen, **When** der Nutzer erneut aufs Tray-Icon klickt, **Then** schließt sich das Flyout.
4. **Given** eine Kachel zeigt ein Live-Bild, **Then** sind darin eingeblendet: „CAM 0n“ und der Kameraname, das aktuelle Datum mit sekundengenauer Uhrzeit sowie ein blinkendes „● REC“.
5. **Given** eine Kamera ist nicht erreichbar oder liefert einen Fehler, **Then** zeigt ihre Kachel animiertes Schneerauschen mit „NO SIGNAL“. Die App versucht es alle 30 s erneut, und sobald der Stream wieder da ist, erscheint das Bild ohne Zutun des Nutzers.
6. **Given** 1, 2, 3–4 oder 5–9 Kameras sind eingerichtet, **Then** hat das Raster 1×1, 2×1, 2×2 bzw. 3×3 Kacheln; nicht belegte Kacheln zeigen ein leeres, dunkles Feld „NO CAMERA“.

---

### User Story 2 – Einzelne Kamera groß ansehen (Priority: P1)

Der Nutzer will eine Kamera genauer anschauen. Ein Klick auf die Kachel lässt sie das ganze
Flyout füllen, und von dort kommt er wieder zurück ins Raster. Optional schaltet er in dieser
Ansicht den Ton ein.

**Why this priority**: Die Kacheln sind klein; ohne Vergrößerung ist auf einer 640×360 großen
Fläche mit vier Kameras kaum etwas zu erkennen.

**Independent Test**: Im offenen Raster eine Kachel anklicken, prüfen, dass sie das Flyout
füllt, dann mit Esc bzw. Doppelklick zurück.

**Acceptance Scenarios**:

1. **Given** das Raster wird angezeigt, **When** der Nutzer eine Kachel anklickt, **Then** füllt diese Kamera das gesamte Flyout (Einzelansicht), mit kurzem Bildstörungs-Übergang.
2. **Given** die Einzelansicht ist aktiv, **When** der Nutzer Esc drückt oder doppelklickt, **Then** erscheint wieder das Raster.
3. **Given** die Einzelansicht ist aktiv, **When** der Nutzer die Tasten 1–9 drückt oder die Pfeiltasten benutzt, **Then** wechselt die Einzelansicht zur entsprechenden bzw. nächsten Kamera.
4. **Given** die Einzelansicht ist aktiv und der Stream hat eine Tonspur, **When** der Nutzer den Lautsprecher-Knopf drückt, **Then** ist der Ton dieser Kamera zu hören; beim Verlassen der Einzelansicht wird wieder stummgeschaltet.
5. **Given** das Raster wird angezeigt, **Then** ist niemals Ton zu hören.

---

### User Story 3 – Kameras verwalten und automatisch erkennen (Priority: P2)

Der Nutzer will eigene Kameras hinzufügen, ohne die Stream-Adressen kennen zu müssen. Er gibt die
Adresse einer Webcam-Seite ein (z. B. hofkamera.weidezaun.net), die App findet die Streams darauf
und bietet sie mit Vorschau zur Übernahme an. Alternativ trägt er Name und Stream-URL von Hand ein.

**Why this priority**: Ohne diese Funktion müsste man die Konfigurationsdatei von Hand bearbeiten.
Das geht für ein MVP (User Story 1 funktioniert mit einer von Hand gepflegten Datei), ist aber für
den Alltag zu umständlich.

**Independent Test**: In den Einstellungen „Von Webseite erkennen“ mit
`https://hofkamera.weidezaun.net` ausführen und prüfen, dass die Streams cam1–cam4 gefunden und
nach Auswahl im Raster angezeigt werden.

**Acceptance Scenarios**:

1. **Given** der Einstellungsdialog ist offen, **When** der Nutzer Name und Stream-URL eingibt und speichert, **Then** erscheint die Kamera als nächster Kanal im Raster.
2. **Given** der Nutzer gibt eine Webseiten-URL zur Erkennung ein, **When** er die Erkennung startet, **Then** lädt die App die Seite unsichtbar (inklusive eingebetteter Seiten und Skripte), sammelt bis zu 15 s lang alle angeforderten HLS-Playlists und zeigt die gefundenen Streams als Liste mit Live-Vorschau und vorgeschlagenem Namen an.
3. **Given** die Erkennung hat Streams gefunden, **When** der Nutzer einige auswählt und übernimmt, **Then** werden sie als Kameras angelegt; Duplikate (gleiche Stream-URL) werden nicht doppelt angelegt.
4. **Given** die Erkennung findet nichts, **Then** sagt die App das verständlich und bietet die manuelle Eingabe an.
5. **Given** mehrere Kameras sind eingerichtet, **When** der Nutzer sie umsortiert, umbenennt oder löscht, **Then** ändern sich Kanalnummern und Raster entsprechend.
6. **Given** die Konfigurationsdatei wurde von Hand bearbeitet, **When** die App startet oder der Nutzer „Konfiguration neu laden“ wählt, **Then** gelten die Änderungen. Ist die Datei ungültig, verwirft die App sie nicht kommentarlos, sondern meldet das und benutzt die zuletzt gültige Konfiguration.
7. **Given** eine Stream-URL braucht ein Sitzungs-Cookie oder leitet weiter (wie bei hofkamera.weidezaun.net), **Then** wird der Stream trotzdem abgespielt.

---

### User Story 4 – Flyout anpinnen, Größe und Position (Priority: P2)

Der Nutzer will die Kameras eine Zeitlang nebenbei beobachten. Er pinnt das Flyout an, damit es
offen und im Vordergrund bleibt, und zieht es auf eine angenehme Größe.

**Why this priority**: Ein Flyout, das bei jedem Klick in ein anderes Fenster verschwindet,
taugt nicht für die dauernde Beobachtung.

**Independent Test**: Flyout öffnen, Pin drücken, in ein anderes Fenster klicken: Flyout bleibt
sichtbar. Am Rand größer ziehen, schließen, wieder öffnen: Größe bleibt erhalten.

**Acceptance Scenarios**:

1. **Given** das Flyout ist offen, **When** der Nutzer den Pin-Knopf drückt, **Then** bleibt es bei Fokusverlust offen und liegt über allen normalen Fenstern.
2. **Given** das Flyout ist angepinnt, **When** der Nutzer den Pin erneut drückt oder aufs Tray-Icon klickt, **Then** wird es abgepinnt bzw. geschlossen.
3. **Given** das Flyout ist offen, **When** der Nutzer es an der oberen oder linken Kante bzw. der oberen linken Ecke größer oder kleiner zieht, **Then** bleibt es im Seitenverhältnis 16:9 und unten rechts verankert; Mindestgröße 320×180, höchstens 80 % der Arbeitsfläche.
4. **Given** der Nutzer hat die Größe geändert, **When** er das Flyout später (auch nach einem Neustart) öffnet, **Then** hat es wieder diese Größe.
5. **Given** die Taskleiste ist nicht unten (links, oben, rechts) oder blendet sich automatisch aus, **Then** öffnet das Flyout in der Ecke an der Taskleiste nahe dem Tray-Bereich und verdeckt die Taskleiste nicht.

---

### User Story 5 – Sequencer (Priority: P3)

Wie bei echten Anlagen schaltet die Einzelansicht automatisch reihum durch alle Kameras.

**Why this priority**: Gehört zum Retro-Gefühl, ist aber nicht nötig, um Kameras anzusehen.

**Independent Test**: Sequencer einschalten und prüfen, dass die Einzelansicht alle 10 s zur
nächsten Kamera wechselt.

**Acceptance Scenarios**:

1. **Given** die Einzelansicht ist aktiv, **When** der Nutzer den Sequencer einschaltet (Knopf „SEQ“ bzw. Taste S), **Then** wechselt die Ansicht alle 10 s (einstellbar 3–120 s) zur nächsten Kamera, mit Bildstörungs-Übergang und „SEQ“-Anzeige im OSD.
2. **Given** der Sequencer läuft, **When** eine Kamera offline ist, **Then** überspringt er sie.
3. **Given** der Sequencer läuft, **When** der Nutzer manuell eine Kamera wählt oder ins Raster zurückkehrt, **Then** stoppt der Sequencer.

---

### User Story 6 – Snapshot (Priority: P3)

Der Nutzer sieht etwas Interessantes und speichert das aktuelle Bild.

**Independent Test**: In der Einzelansicht „Snapshot“ auslösen und prüfen, dass im Zielordner
ein Bild in voller Stream-Auflösung ohne Effekte liegt.

**Acceptance Scenarios**:

1. **Given** eine Kamera zeigt ein Live-Bild (Einzelansicht oder per Rechtsklick auf eine Kachel), **When** der Nutzer „Snapshot“ auslöst (Knopf, Taste P oder Kontextmenü), **Then** wird das aktuelle Bild als PNG in voller Auflösung, ohne Effekte und Einblendungen, im Ordner `Bilder\CCTV Tray` gespeichert, Dateiname `<Kameraname>_<JJJJ-MM-TT_HH-mm-ss>.png`.
2. **Given** der Snapshot wurde gespeichert, **Then** blitzt die Kachel kurz auf, und das OSD zeigt kurz „SNAPSHOT SAVED“.
3. **Given** die Kamera zeigt „NO SIGNAL“, **Then** ist Snapshot nicht möglich (Knopf deaktiviert).

---

### User Story 7 – Tray-Menü, Autostart, Hotkey, Updates (Priority: P2)

Die App läuft unauffällig im Hintergrund, startet auf Wunsch mit Windows, lässt sich per
Tastenkombination aufrufen und hält sich selbst aktuell.

**Independent Test**: Autostart einschalten, neu anmelden: Icon ist im Tray, kein Fenster offen.
Strg+Alt+K öffnet und schließt das Flyout.

**Acceptance Scenarios**:

1. **Given** die App läuft, **When** der Nutzer mit rechts aufs Tray-Icon klickt, **Then** erscheint ein Menü mit: Monitor öffnen, Kameras verwalten…, Darstellung (Farb-Look, Effekte), Autostart mit Windows (an/aus), Konfiguration öffnen, Nach Updates suchen, Über, Beenden.
2. **Given** Autostart ist eingeschaltet, **When** sich der Nutzer bei Windows anmeldet, **Then** startet die App unsichtbar im Tray, ohne das Flyout zu öffnen.
3. **Given** die App läuft, **When** der Nutzer die globale Tastenkombination drückt (Standard Strg+Alt+K, einstellbar), **Then** öffnet bzw. schließt sich das Flyout, egal welches Programm gerade im Vordergrund ist.
4. **Given** die Tastenkombination ist schon von einem anderen Programm belegt, **Then** meldet die App das einmalig per Benachrichtigung und funktioniert ohne Hotkey weiter.
5. **Given** auf GitHub Releases gibt es eine neuere Version, **When** die App startet (höchstens einmal täglich) oder der Nutzer „Nach Updates suchen“ wählt, **Then** lädt die App das Update im Hintergrund und bietet per Benachrichtigung „Neu starten und aktualisieren“ an; ohne Zustimmung wird nichts neu gestartet.
6. **Given** die App wird ein zweites Mal gestartet, **Then** startet keine zweite Instanz; stattdessen öffnet sich das Flyout der laufenden Instanz.

---

### User Story 8 – Darstellung anpassen (Priority: P3)

Der Nutzer stellt den Retro-Look nach seinem Geschmack ein.

**Acceptance Scenarios**:

1. **Given** das Menü „Darstellung“, **When** der Nutzer den Farb-Look wählt, **Then** stehen „Original“ (Standard), „Schwarz-Weiß“ und „Grünstich (Phosphor)“ zur Wahl, und die Änderung wirkt sofort auf alle Kacheln.
2. **Given** das Menü „Darstellung“, **When** der Nutzer einzelne Effekte (Scanlines, Wölbung/Vignette, Flimmern, Bildstörung beim Umschalten, OSD) abschaltet, **Then** verschwinden genau diese Effekte sofort, und die Wahl bleibt gespeichert.

---

### Edge Cases

- **Keine Kameras eingerichtet**: Das Flyout zeigt einen einzelnen Bildschirm mit Testbild bzw. Rauschen und „NO CAMERAS – Rechtsklick aufs Tray-Icon → Kameras verwalten“ sowie einen Knopf, der den Dialog öffnet.
- **Mehr als 9 Kameras**: Gezeigt werden die ersten 9; der Dialog weist darauf hin, dass nur 9 Kanäle ins Raster passen. Weitere sind nur über die Einzelansicht (Tasten/Sequencer) erreichbar.
- **Stream stockt (Puffer leer, eingefrorenes Bild)**: Nach 10 s ohne neues Bild wird die Kachel wie offline behandelt (NO SIGNAL, Neuversuch).
- **Netzwerk komplett weg / Rechner im Standby**: Alle Kacheln zeigen NO SIGNAL. Nach dem Aufwachen bzw. wenn das Netz wieder da ist, verbinden sie sich innerhalb von 30 s wieder; die App stürzt nicht ab.
- **Stream ohne Video (nur Audio) oder nicht abspielbarer Codec**: Die Kachel zeigt „NO SIGNAL“ und im Tooltip bzw. Einstellungsdialog den Grund („Format nicht unterstützt“).
- **Monitor- oder DPI-Wechsel während das Flyout offen ist** (Monitor abgesteckt, Auflösung geändert): Das Flyout setzt sich auf dem Monitor mit dem Tray-Icon unten rechts neu und passt die Größe an die maximal erlaubte an.
- **Flyout geschlossen und innerhalb von 60 s wieder geöffnet**: Die Bilder sind sofort da, ohne Neuverbindung.
- **Flyout geschlossen und nach mehr als 60 s geöffnet**: Die Kacheln zeigen kurz Schneerauschen („CONNECTING…“), bis das Bild da ist.
- **Erkennung auf einer Seite mit Cookie-Banner oder Login**: Gefunden wird nur, was die Seite ohne Interaktion lädt. Bleibt das Ergebnis leer, nennt die App dies als möglichen Grund. Cookies und Logins werden nicht automatisch akzeptiert bzw. eingegeben.
- **Erkennung findet Master- und Varianten-Playlists desselben Streams**: Angezeigt wird nur die Master-Playlist (bzw. pro Stream ein Eintrag).
- **Sehr große Streams (z. B. 4K)**: Im Raster dürfen kleinere Varianten gewählt werden, wenn der Stream sie anbietet; in der Einzelansicht die beste, die zur Fläche passt.
- **Update-Prüfung ohne Internet**: Schlägt still fehl (nur Log), bei manueller Prüfung mit einer verständlichen Meldung.

## Requirements *(mandatory)*

### Functional Requirements

**Tray und Flyout**

- **FR-001**: Die App MUSS ohne Hauptfenster und ohne Taskleisten-Eintrag als Symbol im Infobereich (Tray) laufen.
- **FR-002**: Ein Linksklick aufs Tray-Icon MUSS das Flyout öffnen bzw. schließen.
- **FR-003**: Das Flyout MUSS standardmäßig in der Ecke unten rechts der Arbeitsfläche (über der Taskleiste) des Monitors erscheinen, auf dem das Tray-Icon liegt; bei anders positionierter Taskleiste in der Ecke an der Taskleiste nahe dem Tray-Bereich.
- **FR-004**: Das Flyout MUSS sich bei Fokusverlust schließen, außer es ist angepinnt.
- **FR-005**: Das Flyout MUSS einen Pin-Knopf haben; angepinnt bleibt es offen und liegt über normalen Fenstern.
- **FR-006**: Das Flyout MUSS rahmenlos sein, im 16:9-Format, Standardgröße 640×360 (logische Pixel), skalierbar von 320×180 bis 80 % der Arbeitsfläche, unten rechts verankert; die Größe MUSS gespeichert werden.
- **FR-007**: Es DARF höchstens eine Instanz laufen; ein zweiter Start MUSS das Flyout der laufenden Instanz öffnen.

**Wiedergabe**

- **FR-010**: Die App MUSS HLS-Live-Streams (.m3u8, Master- und Media-Playlists) mit H.264-Video abspielen, inklusive Streams, die per HTTP-Weiterleitung ein Sitzungs-Cookie setzen (wie hofkamera.weidezaun.net).
- **FR-011**: Das Raster MUSS sich nach der Kameraanzahl richten: 1 → 1×1, 2 → 2×1, 3–4 → 2×2, 5–9 → 3×3. Kanäle werden in der Reihenfolge der Kameraliste zeilenweise belegt.
- **FR-012**: Ein Klick auf eine Kachel MUSS die Einzelansicht dieser Kamera öffnen; Esc oder Doppelklick MUSS zurück ins Raster führen; Tasten 1–9 und die Pfeiltasten MÜSSEN in der Einzelansicht die Kamera wechseln.
- **FR-013**: Ton MUSS standardmäßig stumm sein. In der Einzelansicht MUSS ein Lautsprecher-Knopf den Ton dieser Kamera einschalten können; beim Verlassen der Einzelansicht oder Schließen des Flyouts MUSS wieder stummgeschaltet werden.
- **FR-014**: Nach dem Schließen des Flyouts MÜSSEN die Streams noch eine Nachlaufzeit lang weiterlaufen (Standard 60 s, einstellbar 0–600 s) und danach vollständig beendet werden (keine Netzwerkzugriffe für Video mehr).
- **FR-015**: Kann ein Stream nicht geladen werden, bricht er ab oder liefert er 10 s lang kein neues Bild, MUSS die Kachel „NO SIGNAL“ mit Schneerauschen zeigen, und die App MUSS es alle 30 s (einstellbar 5–300 s) erneut versuchen, solange das Flyout offen ist oder die Nachlaufzeit läuft.
- **FR-016**: Während eine Verbindung aufgebaut wird, MUSS die Kachel Rauschen mit „CONNECTING…“ zeigen.

**Retro-Darstellung**

- **FR-020**: Jede Kachel MUSS ein OSD zeigen: „CAM nn“ (zweistellige Kanalnummer) mit Kameranamen in Großbuchstaben, Datum und Uhrzeit (TT.MM.JJJJ HH:MM:SS, Ortszeit, sekündlich aktualisiert) und ein im Sekundentakt blinkendes „● REC“, solange ein Live-Bild läuft.
- **FR-021**: Das OSD MUSS eine Pixel- bzw. Monospace-Schrift mit dunkler Kontur benutzen, damit es auf hellem wie dunklem Bild lesbar ist.
- **FR-022**: Die App MUSS CRT-Effekte über dem Video bieten: Scanlines, Vignette mit leichter Bildschirmwölbung und dezentes Flimmern.
- **FR-023**: Die App MUSS die Farb-Looks „Original“ (Standard), „Schwarz-Weiß“ und „Grünstich (Phosphor)“ bieten, global umschaltbar.
- **FR-024**: Beim Wechsel zwischen Raster, Einzelansicht und Kameras MUSS eine kurze Bildstörung (≤ 300 ms) erscheinen.
- **FR-025**: Jeder Effekt (OSD, Scanlines, Wölbung/Vignette, Flimmern, Bildstörung) MUSS einzeln abschaltbar sein; die Auswahl MUSS gespeichert werden.
- **FR-026**: Das Flyout MUSS einen schmalen, monitorartigen Rahmen haben mit Pin-Knopf, Einstellungs-Knopf und, in der Einzelansicht, Knöpfen für Ton, Sequencer und Snapshot. Die Knöpfe passen zum Retro-Look und blenden sich aus, wenn die Maus länger als 3 s nicht bewegt wird.

**Kameraverwaltung**

- **FR-030**: Ein Einstellungsdialog MUSS das Hinzufügen (Name + Stream-URL), Bearbeiten, Umsortieren und Löschen von Kameras erlauben.
- **FR-031**: Beim manuellen Hinzufügen MUSS die App die URL prüfen und eine Live-Vorschau zeigen, bevor gespeichert wird; ein Fehlschlag wird angezeigt, Speichern bleibt trotzdem möglich (Kamera kann gerade offline sein).
- **FR-032**: Die App MUSS aus einer eingegebenen Webseiten-URL Streams erkennen, indem sie die Seite unsichtbar vollständig lädt (inklusive eingebetteter Seiten und Skripte) und bis zu 15 s lang alle angeforderten HLS-Playlists sammelt.
- **FR-033**: Erkannte Streams MÜSSEN als Auswahlliste mit Live-Vorschau und vorgeschlagenem Namen erscheinen (aus der Seite, sofern ermittelbar, sonst „Kamera n“); pro Stream genau ein Eintrag; bereits eingerichtete Streams sind markiert.
- **FR-034**: Die Erkennung DARF keine Cookie-Banner, Logins oder sonstigen Seiteninteraktionen automatisch ausführen und MUSS abbrechbar sein.
- **FR-035**: Kameras und Einstellungen MÜSSEN in einer menschenlesbaren, von Hand editierbaren Datei im Benutzerprofil gespeichert werden; das Tray-Menü MUSS sie öffnen und neu laden können. Eine ungültige Datei DARF NICHT überschrieben werden; die App meldet den Fehler und benutzt die zuletzt gültige Konfiguration.

**Extras**

- **FR-040**: Ein Sequencer MUSS in der Einzelansicht reihum durch alle erreichbaren Kameras schalten (Intervall Standard 10 s, einstellbar 3–120 s) und bei manueller Kamerawahl stoppen.
- **FR-041**: Snapshot MUSS das aktuelle Videobild in Originalauflösung ohne Effekte und Einblendungen als PNG speichern (Standardordner `Bilder\CCTV Tray`, einstellbar), Dateiname `<Kameraname>_<JJJJ-MM-TT_HH-mm-ss>.png`, und dies kurz im OSD bestätigen.
- **FR-042**: Ein Autostart mit Windows MUSS im Tray-Menü ein- und ausschaltbar sein (Standard: aus); beim Autostart öffnet sich das Flyout nicht.
- **FR-043**: Eine globale Tastenkombination (Standard Strg+Alt+K, einstellbar) MUSS das Flyout öffnen bzw. schließen; ist sie belegt, meldet die App das einmalig und läuft weiter.
- **FR-044**: Die App MUSS per Installer ausgeliefert werden (Startmenü-Eintrag, Deinstallation über die Windows-Einstellungen) und sich aus den GitHub Releases des Projekts aktualisieren: automatische Prüfung höchstens einmal täglich beim Start, manuelle Prüfung über das Tray-Menü; der Neustart zur Aktualisierung erfolgt nur nach Zustimmung.

**Betrieb**

- **FR-050**: Fehler MÜSSEN in eine rotierende Logdatei im Benutzerprofil geschrieben werden (max. 5 Dateien à 1 MB); die App DARF bei Stream- oder Erkennungsfehlern nicht abstürzen.
- **FR-051**: Die App DARF keine Telemetrie senden; Netzwerkzugriffe gehen nur zu eingerichteten Stream-URLs, zu Seiten, die der Nutzer zur Erkennung eingibt, und zur Update-Quelle.
- **FR-052**: Die Oberfläche (Menüs, Dialoge, Meldungen) MUSS deutsch sein; die OSD-Texte im Bild sind englisch im Retro-Stil (CAM, REC, NO SIGNAL, CONNECTING…, SEQ, SNAPSHOT SAVED, NO CAMERA).

### Key Entities

- **Kamera**: Eine Videoquelle. Attribute: Name, Stream-URL, Reihenfolge/Kanal (1–n), aktiviert ja/nein, optional die Herkunftsseite (bei Erkennung). Laufzeitstatus (nicht gespeichert): Verbinden, Live, Kein Signal.
- **Einstellungen**: Flyout-Größe, angepinnt-Zustand beim letzten Schließen (nicht gespeichert, startet immer abgepinnt), Farb-Look, Effekt-Schalter, Nachlaufzeit, Neuversuch-Intervall, Sequencer-Intervall, Hotkey, Snapshot-Ordner, Autostart, Zeitpunkt der letzten Update-Prüfung, Schema-Version.
- **Erkennungsergebnis**: Kurzlebige Liste gefundener Streams einer Seite: Stream-URL, vorgeschlagener Name, Vorschau-Status, „bereits eingerichtet“.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Nach dem Klick aufs Tray-Icon ist das Flyout in unter 300 ms sichtbar; Live-Bilder erscheinen bei laufenden Streams (Nachlauf) sofort, bei Neuverbindung innerhalb von 3 s bei üblicher Breitbandverbindung.
- **SC-002**: Mit den vier 1080p-Beispiel-Streams im 2×2-Raster bleibt die Wiedergabe flüssig (keine sichtbaren Ruckler bei 15 fps) und die CPU-Last der App auf einem aktuellen Mittelklasse-Rechner unter 15 %.
- **SC-003**: Bei geschlossenem Flyout und abgelaufener Nachlaufzeit verbraucht die App keine Netzwerkbandbreite für Video und unter 1 % CPU.
- **SC-004**: Ein Nutzer kann eine neue Webcam über die Seiten-Erkennung in unter 1 Minute einrichten, ohne die Stream-Adresse zu kennen; für hofkamera.weidezaun.net findet die Erkennung alle derzeit live gesendeten Streams.
- **SC-005**: Geht eine Kamera offline, zeigt die Kachel innerhalb von 10 s „NO SIGNAL“; kommt sie zurück, läuft das Bild innerhalb von 35 s wieder, ohne Zutun des Nutzers.
- **SC-006**: Die App läuft 7 Tage am Stück im Tray (inklusive Standby-Phasen und Netzwerkwechseln) ohne Absturz und ohne wachsenden Speicherverbrauch über 300 MB (gemessen bei geschlossenem Flyout; mit vier offenen Kameras gilt ein Richtwert von etwa 400 MB).
- **SC-007**: Das Flyout erscheint auf allen getesteten Konfigurationen (1 und 2 Monitore, DPI 100/150/200 %, Taskleiste unten und oben) vollständig sichtbar in der richtigen Ecke und verdeckt die Taskleiste nicht.
- **SC-008**: Ein Update aus GitHub Releases wird nach Zustimmung in unter 1 Minute installiert, und Kameras und Einstellungen bleiben dabei erhalten.

## Assumptions

- Zielgruppe ist ein einzelner Nutzer auf seinem eigenen Windows-10/11-Rechner (x64); kein Mehrbenutzer- oder Serverbetrieb.
- Die WebView2-Runtime ist vorhanden (Windows 11 Standard); fehlt sie, installiert der Installer sie nach.
- Unterstützt werden öffentlich erreichbare HLS-Streams ohne Login. Streams mit Benutzername/Passwort, RTSP, DASH oder DRM sind in v1 nicht enthalten.
- Aufzeichnung (Video speichern), Bewegungserkennung, Benachrichtigungen bei Ereignissen und PTZ-Steuerung sind nicht Teil von v1.
- Für die Auto-Updates wird ein GitHub-Repository mit Releases angelegt; damit Updates ohne Anmeldung laufen, müssen die Releases öffentlich sein.
- Die Beispiel-Streams (hofkamera.weidezaun.net, H.264 1920×1080 bei 15 fps, nur eine Variante pro Stream) dienen als Referenz für Tests und Leistungsziele; ihre Nutzung zum privaten Ansehen ist erlaubt, da sie öffentlich eingebettet werden.
- Bei der Erstinstallation ist die Kameraliste leer; die Beispiel-Webcams werden nicht vorab eingetragen.
