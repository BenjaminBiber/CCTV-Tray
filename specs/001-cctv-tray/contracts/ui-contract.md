# Contract: Bedienung (Tray, Flyout, Tastatur, Kommandozeile)

## Tray-Icon

| Aktion | Wirkung |
|---|---|
| Linksklick | Flyout öffnen/schließen (Toggle; 250-ms-Schutz gegen Deaktivierungs-Race, R5) |
| Rechtsklick | Kontextmenü (unten) |
| Tooltip | `CCTV Tray – n Kameras (m live)` |

### Kontextmenü (Reihenfolge, deutsch, Icon)

1. **Monitor öffnen** (fett, Standardaktion) – `videocam`
2. ─────
3. **Kameras verwalten…** – `video_settings`
4. **Darstellung** ▸ – `palette`; darin Farb-Look ▸ (●) Original / ( ) Schwarz-Weiß / ( ) Grünstich (Phosphor); ☑ OSD; ☑ Scanlines; ☑ Wölbung & Vignette; ☑ Flimmern
5. **Einstellungen…** (Nachlauf, Neuversuch, Sequencer-Intervall, Hotkey, Snapshot-Ordner) – `settings`
6. ☐ **Autostart mit Windows** – `rocket_launch`
7. ─────
8. **Konfiguration öffnen** (öffnet `settings.json` mit dem Standard-Editor) – `folder_open`
9. **Konfiguration neu laden** – `refresh`
10. **Nach Updates suchen** – `system_update`
11. **Über CCTV Tray** (Version, Lizenzen: hls.js Apache-2.0, VT323 OFL) – `info`
12. ─────
13. **Beenden** – `power_settings_new`

Aufbau (Stil in `Themes/Retro.xaml`, gilt für das Menü und alle Untermenüs):

- Rahmen: dunkler Hintergrund, 1 px Akzentrand (Phosphor-Grün), Schlagschatten; Schrift Consolas 13 wie die Dialoge.
- Eintrag in vier Spalten: Icon (Material Icons, dieselbe TTF wie `wwwroot/fonts`, als WPF-Resource, Zeichen per
  Codepoint aus `MaterialIcons-Regular.codepoints`) · Text · Tastenkürzel · Pfeil `chevron_right` bei Untermenüs.
- Abhakbare Einträge zeigen `check` in der Icon-Spalte; hat der Eintrag ein Icon (Autostart), steht das Häkchen rechts.
  Die Farb-Looks sind eine Auswahlgruppe und zeigen beim gewählten Look einen Punkt `fiber_manual_record`.
- Hover/Tastaturfokus: Akzent-Hintergrund gedimmt, Text in Akzentfarbe; deaktivierte Einträge gedimmt; Trennlinien in Randfarbe.
- Untermenüs öffnen per Maus (Hover/Klick) und Tastatur (Pfeil rechts/Enter, Pfeil links schließt).
- Debug-Build: `CCTVTray.exe --dev-traymenu <ordner>` speichert Menü und Untermenüs bei 100 % und 200 % als PNG.

## Flyout – Maus

| Element / Geste | Raster | Einzelansicht |
|---|---|---|
| Klick auf Kachel | → Einzelansicht dieses Kanals | — |
| Doppelklick | — | → Raster |
| Rechtsklick auf Kachel | Menü: Einzelansicht, Snapshot | Menü: Snapshot, Ton an/aus, Sequencer an/aus, Zurück zum Raster |
| Pin-Knopf (Icon `push_pin`, oben rechts im Rahmen; angeheftet grün hervorgehoben) | Pin an/aus | Pin an/aus |
| Einstellungen (Icon `settings`, oben rechts) | Einstellungen | Einstellungen |
| Schließen (Icon `close`, oben rechts) | ausgeblendet | → Raster (wie `Esc`) |
| Ton (Icon `volume_off`/`volume_up` je nach Zustand) / SEQ / Snapshot (Icon `photo_camera`), unten rechts | ausgeblendet | Ton / Sequencer / Snapshot |
| Ziehen an oberer/linker Kante bzw. oberer linker Ecke | Größe ändern (16:9) | Größe ändern (16:9) |

Die Knöpfe blenden sich nach 3 s ohne Mausbewegung aus und erscheinen bei Bewegung wieder (FR-026).

Icons im Rahmen: Google Material Icons, lokal gebündelt (`wwwroot/fonts/MaterialIcons-Regular.ttf`), als `<span class="material-icons">name</span>`; keine Emojis.

## Flyout – Tastatur (wenn das Flyout den Fokus hat)

| Taste | Raster | Einzelansicht |
|---|---|---|
| `1`–`9` | Einzelansicht Kanal n | Wechsel zu Kanal n (Sequencer stoppt) |
| `←` / `→` | — | vorheriger/nächster Kanal (Sequencer stoppt) |
| `Enter` | Einzelansicht Kanal 1 | — |
| `Esc` | Flyout schließen, nur wenn nicht angepinnt | → Raster |
| `S` | — | Sequencer an/aus |
| `M` | — | Ton an/aus |
| `P` | — | Snapshot |

## Global

| Eingabe | Wirkung |
|---|---|
| Hotkey (Standard `Strg+Alt+K`) | Flyout öffnen/schließen; öffnet auf dem Monitor mit dem Tray-Icon |

## Kommandozeile

| Aufruf | Wirkung |
|---|---|
| `CCTVTray.exe` | Start im Tray; wenn bereits laufend → Flyout der laufenden Instanz öffnen |
| `CCTVTray.exe --autostart` | Start im Tray ohne Flyout (vom Run-Key verwendet) |
| `CCTVTray.exe --show` | wie ohne Argument, öffnet aber auch beim Erststart das Flyout |
| Velopack-Hooks (`--veloapp-*`) | werden von `VelopackApp.Build().Run()` vor allem anderen verarbeitet |

## OSD-Texte (englisch, Großbuchstaben)

`CAM 01 <NAME>` · `08.12.2026 14:03:27` · `● REC` · `CONNECTING…` · `NO SIGNAL` · `NO CAMERA` ·
`NO CAMERAS` · `SEQ` · `SNAPSHOT SAVED` · `SNAPSHOT FAILED` · `AUDIO ON`
