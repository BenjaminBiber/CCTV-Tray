# Validierung (quickstart.md)

Ergebnisse der Prüfszenarien V29–V40 aus `quickstart.md` für die Bewegungserkennung, Stand 2026-12-09 (Debug-Build,
Windows 11, Intel Core i7-14700 mit 28 logischen Kernen, synthetische Prüfclips aus `tools/make-motion-clips.ps1`).

Bedeutung der Ergebnisse:

- **bestanden**: automatisiert geprüft, Nachweis in der Spalte „Nachweis“.
- **teilweise**: der automatisierbare Teil ist bestanden; der Rest ist „nicht automatisiert prüfbar“ (Grund dabei).
- **nicht automatisiert prüfbar**: braucht einen Menschen oder Hardware, die beim Lauf fehlt (Grund in der Zeile).
- **offen**: noch nicht geprüft.

Alle Läufe mit `CCTVTRAY_HOME=<temporärer Ordner>`; Build 0 Warnungen, `dotnet test` 628/628, `node --test` 126/126.
`verify-motion.ps1`, `verify-motion-list.ps1` und `verify-motion-zones.ps1` liefen hintereinander, alle Exit-Code 0.

| Szenario | Datum | Ergebnis | Nachweis |
|---|---|---|---|
| V29 | 2026-12-09 | bestanden | `tools/verify-motion.ps1`: je 1 Ereignis für `moving-box`, `small-box`, `fmp4-box`; `two-phases` genau 1, Beginn 10,7 s nach Clipstart, Ende gesetzt; Bilder 1280×720, Vorschau 320×180 (SC-201: 4/4 Clips mit Bewegung erkannt). |
| V30 | 2026-12-09 | bestanden | `tools/verify-motion.ps1`: 0 Ereignisse für `still-noise`, `light-ramp`, `zone-only` (Zone oben links) und die Offline-Kamera (7 Versuche mit Backoff) (SC-201). |
| V31 | 2026-12-09 | teilweise | `tools/verify-motion.ps1`: Segment-Eintreffen → Ereignis 87–2122 ms (≤ 3000 ms laut Log-Zeitstempel), Ereignis → Markierung 3 ms bzw. 236 ms inkl. WebView-Start (SC-202). Nicht automatisiert prüfbar: das Blinken von `MOTION` und das Verschwinden 5 s nach Ende (nur Log und Screenshot, kein Mensch sieht hin). |
| V32 | 2026-12-09 | teilweise | `MotionViewPolicyTests` (`Open_NoInteraction_SwitchesToCamera`, `AutoSwitched_RestoresAfterQuiet`, `OtherCamera_SwitchesOnlyAfterDwell`, `NoReturnWhileMotionActive`) und `motion.test.mjs` (Rückkehr in Raster bzw. vorherige Einzelansicht). Nicht automatisiert prüfbar: Umschalten im laufenden Raster Ende-zu-Ende – die Prüfskripte bedienen das Flyout, wodurch die 60-s-Sperre greift; ein Lauf ohne Bedienung bräuchte 60 s Leerlauf mit offenem Flyout und ist nicht im Skript. |
| V33 | 2026-12-09 | bestanden | `tools/verify-motion.ps1` Teil H: 1 Markierung, 0 Umschaltbefehle; `MotionViewPolicyTests.Open_InteractionWithin60s_OnlyMarks`, `Disabled_NoAction`. |
| V34 | 2026-12-09 | bestanden | `tools/verify-motion.ps1` Teil G: Vordergrundfenster vorher = nachher (SC-204), Einzelansicht markiert, Screenshot `artifacts/motion-marked.png`, Schließen 30,8 s nach Ende der Markierung. |
| V35 | 2026-12-09 | teilweise | `MotionViewPolicyTests`: `Fullscreen_DoesNotOpen`, `AutoShown_ClosesAfterQuiet_ThenCooldownBlocksSameCamera`, `Cooldown_EndsAfter120s`, `AutoOpenOff_DoesNotOpen`, `AutoSwitchOff_DoesNotSwitch`, `AutoShown_PinPreventsAutoClose`. Nicht automatisiert prüfbar: echte Vollbild-Anwendung bzw. „Nicht stören“ (Windows-Zustand, den das Skript nicht herstellt). |
| V36 | 2026-12-09 | bestanden | `tools/verify-motion-zones.ps1` Teil B/C: neue Kamera aus/5/keine Zonen, Lasthinweis bei 5 überwachten Kameras, ohne ffmpeg gesperrt mit Hinweis „ffmpeg fehlt im Programmordner“. |
| V37 | 2026-12-09 | bestanden | `tools/verify-motion-zones.ps1` Teil A/B: Standbild geladen, Zone `{"x":0.005,"y":0.005,"width":0.355,"height":0.355}` gespeichert, 0 Neustarts, 0 neue Ereignisse in 21,4 s bis Clipende; Offline: „Kein Bild … Erneut versuchen“; Screenshot `artifacts/zone-editor.png` (auch `docs/screenshots/motion-zones.png`). |
| V38 | 2026-12-09 | bestanden | `tools/verify-motion.ps1` Teile A–F: Kamera aus 1053 ms, globaler Schalter aus 1051 ms (6 → 0 ffmpeg), Standby 0 ffmpeg / Resume 8 Pipelines, Absturz erkannt und 1 Neustart ohne Unterbrechung anderer Kameras, Job-Objekt 7 → 0 ffmpeg nach hartem Beenden, ohne ffmpeg Log-Hinweis und 0 Dekoder. |
| V39 | 2026-12-09 | teilweise | `tools/verify-motion-list.ps1`: 18/18 PASS (Anzahl, neueste zuerst, Filter, keine Dateisperre, „Alle löschen“ Nein/Ja, Index und Bilder leer, Schließen, Escape); Screenshot `artifacts/motion-list.png` (auch `docs/screenshots/motion-list.png`). Nicht automatisiert prüfbar: Doppelklick öffnet die Standard-Bildanzeige und „Kamera anzeigen“ (würde fremde Programme bzw. den Monitor im Skript öffnen; nicht im Skript). |
| V40 | 2026-12-09 | bestanden | `tools/measure.ps1 -Motion` (2 × 1080p/15 fps, 60 s): 0,19 % CPU und 75 MB zusätzlich je Kamera (SC-203 ≤ 5 % / ≤ 80 MB), 518 Frames, 0 Unterbrechungen. `tools/measure.ps1 -Soak` (30 min, 3 Prüfclip-Kameras als Schleife, Flyout zu): App + Dekoder Minute 5 141 MB, größter Zuwachs danach +2,3 % (Minute 9), ab Minute 14 ~96 MB; 3 Dekoder durchgehend, 155 Ereignisse, 0 Unterbrechungen, 0 verwaiste ffmpeg nach dem Beenden. Aufräumen (SC-205): `MotionEventStoreTests.Retention_*` (7 Tage, 500 MB, älteste zuerst). |

## Release 0.3.0 (Stand 2026-12-09)

| Prüfung | Ergebnis | Nachweis |
|---|---|---|
| Release auf GitHub | bestanden | `gh release view v0.3.0 --repo BenjaminBiber/CCTV-Tray`: Tag `v0.3.0`, kein Entwurf; Assets `CCTVTray-win-Setup.exe` (160 MB), `CCTVTray-win-Portable.zip`, `CCTVTray-0.3.0-full.nupkg`, `CCTVTray-0.3.0-delta.nupkg`, `RELEASES`, `releases.win.json`. |
| Workflows | bestanden | `gh run list`: `Release` (48256665112, 2 min 10 s) und `Build` (48256665274, 1 min 53 s) für den Merge von CCTV-0044 auf `main` beide `success`; der Release-Lauf endet mit `vpk pack` und `vpk upload github`. |
| Start aus dem Release-Artefakt | bestanden | `CCTVTray.exe --show` aus `CCTVTray-win-Portable.zip` (heruntergeladenes Release-Asset), `CCTVTRAY_HOME=<temporärer Ordner>`: Log beginnt mit `CCTV Tray 0.3.0.0 startet`, Tray-Icon erstellt, Flyout gezeigt, Web-Oberfläche bereit; `MotionMonitorService` läuft an (`Bewegung: Aufräumen in …\Bewegung, 0 Ereignisse gelöscht`, 5 s nach dem Start). Prozess nach 15 s laufend, danach beendet. |
| Installation per `Setup.exe --silent` | nicht ausgeführt | Auf dem Rechner ist bereits eine Installation (0.2.0, `%LocalAppData%\CCTVTray`, lief). `Setup.exe` würde deren Verknüpfungen und Registry-Einträge überschreiben; deshalb wurde dasselbe Release-Paket als Portable-Variante in einem eigenen Ordner gestartet. Die Test-Dateien liegen im Temp-Ordner, es gab keine selbst angelegte Installation zu entfernen; die vorhandene Installation wurde nicht verändert. |
