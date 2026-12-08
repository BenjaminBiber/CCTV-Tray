// Bildet Stream-URLs auf den virtuellen Proxy-Host ab (contracts/stream-proxy.md).
// Das Gegenstück in C# ist ProxyUrl (CctvTray.Core.Playback).

export const PROXY_ORIGIN = 'https://proxy.cctv.invalid';

/**
 * Bildet eine Original-URL auf `https://proxy.cctv.invalid/{scheme}/{authority}/{path}?{query}` ab.
 * Host kleingeschrieben und als Punycode, Standardport weggelassen, Fragment entfällt.
 * @param {string} url absolute http- oder https-URL
 * @returns {string}
 */
export function toProxy(url) {
  let parsed;
  try {
    parsed = new URL(url);
  } catch {
    throw new TypeError(`Ungültige URL: ${url}`);
  }
  if (parsed.protocol !== 'http:' && parsed.protocol !== 'https:') {
    throw new TypeError('Nur http- und https-URLs können abgebildet werden.');
  }
  const scheme = parsed.protocol.slice(0, -1);
  return `${PROXY_ORIGIN}/${scheme}/${parsed.host}/${parsed.pathname.slice(1)}${parsed.search}`;
}
