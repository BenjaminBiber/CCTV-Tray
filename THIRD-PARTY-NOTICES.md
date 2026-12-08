# Third-Party Notices

CCTV Tray steht unter der [MIT-Lizenz](LICENSE). Es enthält bzw. verwendet die folgenden Komponenten Dritter.

## Mitgelieferte Web-Komponenten

| Komponente | Version | Lizenz | Ort im Repo |
|---|---|---|---|
| [hls.js](https://github.com/video-dev/hls.js) | 1.7.4 | Apache License 2.0 | `src/CctvTray.App/Web/wwwroot/vendor/hls.min.js`, Lizenztext: [`LICENSE-hls.js`](src/CctvTray.App/Web/wwwroot/vendor/LICENSE-hls.js) |
| [VT323](https://fonts.google.com/specimen/VT323) (Peter Hull) | – | SIL Open Font License 1.1 | `src/CctvTray.App/Web/wwwroot/fonts/VT323-Regular.ttf`, Lizenztext: [`OFL.txt`](src/CctvTray.App/Web/wwwroot/fonts/OFL.txt) |
| [Material Icons](https://github.com/google/material-design-icons) (Google) | Commit `10ecc14` | Apache License 2.0 | `src/CctvTray.App/Web/wwwroot/fonts/MaterialIcons-Regular.ttf`, Lizenztext: [`LICENSE-MaterialIcons.txt`](src/CctvTray.App/Web/wwwroot/fonts/LICENSE-MaterialIcons.txt) |

## NuGet-Pakete

| Paket | Lizenz | Verwendung |
|---|---|---|
| Microsoft.Web.WebView2 | BSD-3-Clause-artige Microsoft-Lizenz (siehe Paket) | App |
| H.NotifyIcon.Wpf | MIT | App |
| CommunityToolkit.Mvvm | MIT | App |
| Microsoft.Extensions.Hosting | MIT | App |
| Serilog.Extensions.Logging | Apache License 2.0 | App |
| Serilog.Sinks.File | Apache License 2.0 | App |
| Velopack | MIT | App, Installer und Updates |
| xunit.v3 | Apache License 2.0 | nur Tests |
| Microsoft.NET.Test.Sdk | MIT | nur Tests |
| Microsoft.Extensions.TimeProvider.Testing | MIT | nur Tests |

Die Versionen stehen in [`Directory.Packages.props`](Directory.Packages.props).

## Bildmaterial in `docs/screenshots/`

Die Screenshots zeigen Bilder aus den offenen Filmen der Blender Foundation, abgespielt über öffentliche Test-Streams:

- *Big Buck Bunny* – © Blender Foundation | www.bigbuckbunny.org – [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/)
- *Tears of Steel* – © Blender Foundation | mango.blender.org – [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/)

Die Bilder sind unverändert bis auf die Effekte der App (OSD, Scanlines, Wölbung).
