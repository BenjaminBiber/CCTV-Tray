# Contract: Stream-Proxy-URLs (v1)

Zweck: HLS-Playlists und -Segmente ohne CORS-Freigabe und mit (partitionierten) Sitzungs-Cookies
in der WebView abspielen. Hintergrund und Begründung stehen in [research.md › R1](../research.md).

## URL-Schema

```text
https://proxy.cctv.invalid/{scheme}/{authority}/{path}?{query}

scheme    = "http" | "https"
authority = host[:port]   (Host in Kleinbuchstaben, IDN als Punycode)
path      = Original-Pfad ohne führenden "/", Segmente unverändert (bereits percent-encoded)
query     = Original-Query unverändert (inkl. session=…)
```

Beispiele:

| Original | Proxy |
|---|---|
| `https://hofkamera.weidezaun.net/hls/cam1/index.m3u8` | `https://proxy.cctv.invalid/https/hofkamera.weidezaun.net/hls/cam1/index.m3u8` |
| `https://hofkamera.weidezaun.net/hls/cam1/video1_stream.m3u8?session=abc` | `https://proxy.cctv.invalid/https/hofkamera.weidezaun.net/hls/cam1/video1_stream.m3u8?session=abc` |
| `http://192.168.1.20:8888/live/cam/index.m3u8` | `https://proxy.cctv.invalid/http/192.168.1.20:8888/live/cam/index.m3u8` |

`toProxy(url)` (JS, `proxy-url.js`) und `ProxyUrl.TryParse(proxyUrl, out Uri original)` (C#, Core)
sind zueinander invers. Beide werden mit denselben Testfällen (Tabelle oben + Sonderzeichen,
Port, IPv6 `[::1]`) geprüft.

## Verhalten des Hosts (`StreamProxyHandler`)

| Situation | Antwort an die WebView |
|---|---|
| Ziel-Host nicht in der Whitelist | `403`, Body leer, Log `warn` |
| Upstream erfolgreich | Upstream-Status, Body gestreamt, `Content-Type` übernommen, `Cache-Control: no-store` |
| Upstream-Redirect | wird intern verfolgt (max. 5), Ziel-Host wird zur Whitelist der Kamera hinzugefügt |
| Upstream-Fehler (DNS, TLS, Timeout 10 s) | `502`, Header `X-Cctv-Error: <kurzgrund>` |
| Methode ≠ GET/HEAD | `405` |

- **Whitelist**: Hosts aller aktivierten Kameras plus Hosts, die beim Abspielen über Redirects
  bzw. absolute Playlist-URLs erreicht wurden. Sie wird bei jeder `config`-Änderung neu aufgebaut.
- **Cookies**: ein `CookieContainer` pro Kamera-Host-Gruppe. Der Lebenszyklus endet mit
  `streams.stop`, damit sich die Sitzung beim nächsten Start neu bildet.
- **Request-Header an Upstream**: `User-Agent` der WebView, `Accept`, `Range` (falls vorhanden).
  Es werden **keine** WebView-Cookies und kein `Referer` von `app.cctv.invalid` weitergegeben.
- **Response-Header an die WebView**: nur `Content-Type`, `Content-Length`, `Content-Range`,
  `Accept-Ranges`, plus `Cache-Control: no-store`.
