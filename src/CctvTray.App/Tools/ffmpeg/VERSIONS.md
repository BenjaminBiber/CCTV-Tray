# Gebündeltes ffmpeg

Die Binärdateien in diesem Ordner sind nicht eingecheckt; `tools/fetch-ffmpeg.ps1` lädt sie.

| Feld | Wert |
|---|---|
| ffmpeg-Version | n9.1-12-g79619c55e3 (Zweig 9.1) |
| Build | [BtbN/FFmpeg-Builds](https://github.com/BtbN/FFmpeg-Builds), Release `autobuild-2026-12-07-13-42` |
| Asset | `ffmpeg-n9.1-12-g79619c55e3-win64-lgpl-shared-9.1.zip` |
| SHA-256 | `0a815b30835695c08bdcc280ae288378d636f3d42f1421521ce74df3ce9e0a4c` |
| Variante | `win64-lgpl-shared` (Konfiguration `--enable-version3 --enable-shared`, ohne `--enable-gpl`/`--enable-nonfree`) |
| Lizenz | GNU LGPL v3 bzw. später (wegen `--enable-version3`), Text: [`LICENSE-ffmpeg.txt`](LICENSE-ffmpeg.txt) |
| Quellcode | https://github.com/FFmpeg/FFmpeg/tree/79619c55e3, Build-Skripte: https://github.com/BtbN/FFmpeg-Builds |
| H.264-Encoder | `h264_mf`, `libopenh264` |
| Eingabegeräte | `dshow` |

Mitgeliefert werden nur `ffmpeg.exe` und die DLLs `avcodec-63`, `avdevice-63`, `avfilter-12`,
`avformat-63`, `avutil-61`, `swresample-7`, `swscale-10` (zusammen etwa 160 MB). Der Shared-Build
ist gewählt, weil sein ZIP halb so groß ist wie das statische (83 MB statt 179 MB) und die nötigen
Dateien gleich groß bleiben.

Version anheben: neues datiertes Asset wählen, `-Url`/`-Sha256` in `tools/fetch-ffmpeg.ps1`,
die DLL-Namen dort und diese Datei anpassen.
