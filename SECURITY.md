# Sicherheitsrichtlinie

## Unterstützte Versionen

Sicherheitskorrekturen gibt es nur für das jeweils neueste Release. Die App aktualisiert sich selbst
über GitHub Releases; „Nach Updates suchen“ im Tray-Menü holt es sofort.

## Schwachstelle melden

Bitte **kein** öffentliches Issue anlegen. Melde Schwachstellen vertraulich über
[GitHub Security Advisories](https://github.com/BenjaminBiber/CCTV-Tray/security/advisories/new).

Hilfreich sind: betroffene Version, Schritte zum Nachstellen, erwartete und tatsächliche Wirkung.
Du bekommst in der Regel innerhalb von sieben Tagen eine Rückmeldung.

## Hinweise zum Umfang

- CCTV Tray lädt nur die Stream-URLs, die du selbst einträgst oder auf einer von dir angegebenen Seite erkennen lässt.
- Alle Anfragen laufen über einen Proxy in der App; Cookies werden pro Kamera getrennt gehalten.
- Es gibt keine Telemetrie und keine Ressourcen von CDNs zur Laufzeit.
