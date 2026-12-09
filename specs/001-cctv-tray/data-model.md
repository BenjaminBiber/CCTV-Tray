# Data Model: CCTV Tray

**Feature**: [spec.md](spec.md) | **Research**: [research.md](research.md)

Gespeichert wird nur die Konfiguration (eine JSON-Datei, Schema:
[contracts/settings.schema.json](contracts/settings.schema.json)). Alles andere ist Laufzeitzustand.

## 1. `AppSettings` (persistiert, Wurzelobjekt)

| Feld | Typ | Standard | Regeln | Quelle |
|---|---|---|---|---|
| `schemaVersion` | int | `2` | ≥ 1; ältere Versionen werden migriert (1→2 entfernt `appearance.switchGlitch`), unbekannte höhere Version → als ungültig behandeln | R9 |
| `cameras` | `Camera[]` | `[]` | max. 32 Einträge; `id` eindeutig; `streamUrl` eindeutig (normalisiert) | FR-030 |
| `flyout` | `FlyoutSettings` | s. u. | | FR-006 |
| `appearance` | `AppearanceSettings` | s. u. | | FR-023, FR-025 |
| `playback` | `PlaybackSettings` | s. u. | | FR-014, FR-015, FR-040 |
| `stream` | `StreamSettings` | s. u. | optional, fehlt er, gelten die Standardwerte (keine neue `schemaVersion`) | 002: FR-102, FR-104, FR-106 |
| `motion` | `MotionSettings` | s. u. | optional, fehlt er, gelten die Standardwerte (keine neue `schemaVersion`) | 003: FR-207, FR-209 |
| `hotkey` | string | `"Ctrl+Alt+K"` | parsebar (Modifier `Ctrl`/`Alt`/`Shift`/`Win` + Taste); `""` = aus | FR-043 |
| `snapshotFolder` | string? | `null` (→ `Bilder\CCTV Tray`) | absoluter Pfad, falls gesetzt | FR-041 |
| `lastUpdateCheckUtc` | DateTimeOffset? | `null` | | FR-044 |

Der Autostart wird **nicht** in der Datei gespeichert. Maßgeblich ist der Registry-Eintrag
(R10), damit beide nie auseinanderlaufen.

## 2. `Camera`

| Feld | Typ | Regeln |
|---|---|---|
| `id` | Guid | vom System vergeben, stabil |
| `name` | string | 1–40 Zeichen, getrimmt; wird im OSD in Großbuchstaben angezeigt |
| `streamUrl` | string | absolute `http`/`https`-URL; Pfad endet typischerweise auf `.m3u8` (nicht erzwungen: manche Server liefern Playlists ohne Endung) |
| `enabled` | bool | Standard `true`; deaktivierte Kameras belegen keinen Kanal |
| `sourcePageUrl` | string? | Seite, aus der die Kamera erkannt wurde (nur Info) |
| `motion` | `CameraMotionSettings` | optional, Standard: Erkennung aus (s. 5c) |

**Abgeleitet**: `channel` (1-basiert) = Position unter den *aktivierten* Kameras in Listenreihenfolge.
Ins Raster kommen nur die Kanäle 1–9 (Edge Case „mehr als 9“).

**Normalisierung für die Duplikatprüfung**: Schema und Host in Kleinbuchstaben, Standard-Port
entfernen, Query-Parameter `session`, `cookieCheck`, `token`, `_HLS_*` entfernen, Fragment entfernen.

## 3. `FlyoutSettings`

| Feld | Typ | Standard | Regeln |
|---|---|---|---|
| `widthDip` | double | `640` | ≥ 320; Höhe = Breite × 9/16; Obergrenze 80 % der Arbeitsfläche wird zur Laufzeit erzwungen, nicht beim Speichern |

Der Pin-Zustand wird nicht gespeichert (das Flyout startet immer abgepinnt; siehe Spec, Key Entities).

## 4. `AppearanceSettings`

| Feld | Typ | Standard |
|---|---|---|
| `colorLook` | enum `original` \| `blackWhite` \| `phosphorGreen` | `original` |
| `osd` | bool | `true` |
| `scanlines` | bool | `true` |
| `curvature` | bool (Wölbung + Vignette) | `true` |
| `flicker` | bool | `true` |

## 5. `PlaybackSettings`

| Feld | Typ | Standard | Bereich |
|---|---|---|---|
| `graceSeconds` | int | `60` | 0–600 |
| `retrySeconds` | int | `30` | 5–300 |
| `stallSeconds` | int | `10` | 5–60 |
| `sequencerSeconds` | int | `10` | 3–120 |

### 5a. `StreamSettings` (specs/002-eigener-stream)

| Feld | Typ | Standard | Regeln |
|---|---|---|---|
| `videoDevice` | string? | `null` (nicht gewählt) | DirectShow-Name der Webcam; nicht leer, falls gesetzt |
| `audioDevice` | string? | `null` (kein Ton) | DirectShow-Name des Mikrofons; nicht leer, falls gesetzt |
| `quality` | enum `480p` \| `720p` \| `1080p` | `720p` | jeweils 15 fps |
| `port` | int | `47110` | 1024–65535 |
| `token` | string? | `null` (wird beim ersten Senden erzeugt) | Base64url ohne Padding, ≥ 22 Zeichen |
| `bindAddress` | string? | `null` (automatisch) | IPv4-Adresse in Punktschreibweise |

### 5b. `MotionSettings` (specs/003-bewegungserkennung, `motion`)

Optional; fehlt der Abschnitt, gelten die Standardwerte (keine neue `schemaVersion`).

| Feld | Typ | Standard | Bereich |
|---|---|---|---|
| `enabled` | bool | `true` | globaler Schalter „Bewegungserkennung“ |
| `autoOpen` | bool | `true` | „Bei Bewegung Monitor öffnen“ |
| `autoSwitch` | bool | `true` | „Bei Bewegung auf Kamera umschalten“ |
| `quietSeconds` | int | `30` | 5–600 |
| `interactionGraceSeconds` | int | `60` | 0–3600 |
| `reopenCooldownSeconds` | int | `120` | 0–3600 |
| `retentionDays` | int | `7` | 1–365 |
| `maxStorageMb` | int | `500` | 10–100000 |

### 5c. `CameraMotionSettings` (`cameras[].motion`)

Optional; fehlt der Abschnitt, gelten die Standardwerte.

| Feld | Typ | Standard | Regeln |
|---|---|---|---|
| `enabled` | bool | `false` | „Bewegung erkennen“ |
| `sensitivity` | int | `5` | 1–10 (1 = Δ 40 / 3 %, 5 = Δ 25 / 0,8 %, 10 = Δ 12 / 0,2 %, dazwischen linear) |
| `ignoreZones` | `IgnoreZone[]` | `[]` | höchstens 8; je `x`, `y`, `width`, `height` 0–1 mit `x + width ≤ 1`, `y + height ≤ 1` |

### 5d. `MotionEvent` (Index `Bewegung\events.jsonl`)

Eine JSON-Zeile beim Beginn, eine zweite mit gleicher `id` beim Ende, eine dritte, wenn der Clip erst nach dem Ende
fertig ist; beim Laden gewinnt die letzte Zeile. Ein nicht lesbarer Index wird als `events.jsonl.bak` beiseitegelegt.
Fehlende Felder sind `null` (ältere Zeilen ohne Clip laden unverändert).

| Feld | Typ | Regeln |
|---|---|---|
| `id` | Guid | eindeutig |
| `cameraId` | Guid | |
| `cameraName` | string | Name zum Zeitpunkt des Ereignisses |
| `startUtc` | DateTimeOffset | |
| `endUtc` | DateTimeOffset? | fehlt, solange die Bewegung läuft |
| `peak` | double | größter Anteil geänderter Fläche (0–1) |
| `imageFile` / `thumbFile` | string? | relativ zum Ereignisordner, `yyyy-MM-dd\<Kamera>_<HHmmss>.jpg` bzw. `_thumb.jpg` |
| `clipFile` | string? | Videoclip `yyyy-MM-dd\<Kamera>_<HHmmss>.mp4` (H.264 ohne Ton, faststart); fehlt ohne Clip oder bei Fehler |
| `trackFile` | string? | Spur `yyyy-MM-dd\<Kamera>_<HHmmss>.track.json`: `{"version":1,"points":[{"offsetMs","x","y","width","height"}]}`, Zeit ab Clipbeginn in ms, Rechteck relativ 0–1 |
| `clipDurationMs` | long? | Länge des Clips, höchstens 60 000 |

## 6. Laufzeitzustände

### 6.1 `TileState` (pro Kachel, JS – `tile-state.js`)

```text
          start                 erster Frame
  idle ─────────► connecting ───────────────► live
   ▲                 ▲  │ fataler Fehler /       │ fataler Fehler /
   │ stop            │  │ Timeout 15 s           │ Stall ≥ stallSeconds
   │                 │  ▼                        ▼
   └──────────── nosignal ◄────────────────────────┘
        stop       │  ▲
                   │  └─ Retry-Timer (retrySeconds) / online / Resume
                   └────► connecting
```

- In jedem Zustand führt `stop` zu `idle` (Nachlauf abgelaufen).
- Anzeige: `connecting` → Rauschen + „CONNECTING…“; `live` → Video + OSD + „● REC“;
  `nosignal` → Rauschen + „NO SIGNAL“; leere Rasterzelle → „NO CAMERA“ (kein Tile-Objekt).

### 6.2 `StreamLifecycle` (global, C# – Core)

```text
            FlyoutOpened                      FlyoutClosed
  Stopped ───────────────► Running ─────────────────────────► Grace
     ▲                        ▲                               │  │
     │                        └──────── FlyoutOpened ─────────┘  │
     └──────────────────── GraceElapsed (graceSeconds) ──────────┘
```

Ausgänge: `Running` beim Eintritt → `streams.start` (+ ggf. `TryResume`);
`Stopped` beim Eintritt → `streams.stop` + `TrySuspendAsync`. Bei `graceSeconds = 0` geht es direkt zu `Stopped`.

### 6.3 `ViewState` (JS)

| Feld | Typ | Bedeutung |
|---|---|---|
| `mode` | `grid` \| `single` | aktuelle Ansicht |
| `focusedChannel` | int? | Kanal in der Einzelansicht |
| `audioOn` | bool | nur in `single`; beim Verlassen → `false` (FR-013) |
| `sequencer` | bool | nur in `single`; stoppt bei manueller Wahl oder `grid` (FR-040) |

### 6.4 `GridLayout` (rein, JS – `grid-layout.js`)

`layoutFor(n)`: 0 → leerer Zustand „NO CAMERAS“; 1 → 1×1; 2 → 2×1; 3–4 → 2×2; 5–9 → 3×3;
> 9 → 3×3 mit den ersten 9 Kanälen. Ausgabe: `{cols, rows, cells:[channel|null]}`.

### 6.5 `DiscoveryResult` (kurzlebig, C#)

| Feld | Typ | Bedeutung |
|---|---|---|
| `streamUrl` | string | normalisierte Master-Playlist-URL |
| `suggestedName` | string | Namensvorschlag (R8) |
| `isMaster` | bool | Diagnose |
| `alreadyConfigured` | bool | Duplikat zu einer vorhandenen Kamera (FR-033) |
| `selected` | bool | Auswahl im Dialog; Standard = `!alreadyConfigured` |

### 6.6 `FlyoutPlacement` (rein, C# – Core)

Eingabe: `iconRect?`, `monitorRect`, `workRect`, `taskbarRect?`, `dpiScale`, `requestedWidthDip`.
Ausgabe: `Rect` in physischen Pixeln + `Corner` (`BottomRight` | `BottomLeft` | `TopRight` | `TopLeft`).
Regeln: 16:9; Breite auf [320 DIP, 80 % der Arbeitsfläche] begrenzt; 8 DIP Abstand zum Rand bzw.
zur Taskleiste; Ecke = Taskleistenkante × Seite des Tray-Bereichs (R4).
