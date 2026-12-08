# CCTV Tray

Windows-Tray-App, die HLS-Webcams als Retro-Überwachungsmonitor in einem Flyout unten rechts zeigt.

## Quellen der Wahrheit

- Anforderungen: `specs/001-cctv-tray/spec.md`
- Technik und Struktur: `specs/001-cctv-tray/plan.md`, Entscheidungen R1–R14 in `research.md`
- Formate: `specs/001-cctv-tray/data-model.md`, `specs/001-cctv-tray/contracts/`
- Prüfszenarien V1–V20: `specs/001-cctv-tray/quickstart.md`
- Projektprinzipien: `.specify/memory/constitution.md`

Weicht Code davon ab, wird das Dokument im selben Commit angepasst und die Abweichung im Ticket kommentiert.

## Befehle

```powershell
dotnet build CctvTray.slnx -c Debug
dotnet test CctvTray.slnx
node --test "src/CctvTray.App/Web/tests/*.test.mjs"
dotnet run --project src/CctvTray.App
```

## Regeln

- .NET 10 (`net10.0` / `net10.0-windows`), C# mit Nullable, Warnungen sind Fehler.
- Eine Klasse pro Datei; Logik ohne UI gehört nach `src/CctvTray.Core` und bekommt xUnit-Tests.
- JS: ES-Module ohne Bundler und ohne npm-Abhängigkeiten; reine Logikmodule mit `node --test`.
- Oberfläche Deutsch, OSD-Texte Englisch in Großbuchstaben.
- Keine CDN-Ressourcen zur Laufzeit; Drittkomponenten liegen unter `src/CctvTray.App/Web/wwwroot/vendor/` bzw. `fonts/`.
- Commits nach Conventional Commits (`feat:`, `fix:`, `test:`, `docs:`, `ci:`, `chore:`).
- Nicht pushen, keine Tags setzen. Der Push von `main` nach GitHub geschieht außerhalb der Tickets.
  Ein Release entsteht in GitHub Actions, sobald `<Version>` in `Directory.Build.props` auf GitHub-`main` steigt.
- Keine Screenshots oder Videos fremder Webcams ins Repo; für Bilder die Test-Streams aus `README.md` verwenden.
