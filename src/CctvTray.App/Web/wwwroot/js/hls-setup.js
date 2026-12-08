// Konfiguration von hls.js für den Stream-Proxy (research.md › R1, R13) und Gründe für `tile.state`.

/**
 * Leitet eine Loader-Klasse ab, die als Antwort-URL immer die angefragte Original-URL meldet.
 * Ohne das löst hls.js relative Playlist- und Segmentpfade gegen `xhr.responseURL` auf, also
 * gegen die Proxy-Adresse; wurzelrelative Pfade (`/hls/…`) und Redirect-Ziele gingen dann verloren.
 * @param {new (config: object) => {load(context: object, config: object, callbacks: object): void}} Base
 */
export function originalUrlLoader(Base) {
  return class OriginalUrlLoader extends Base {
    load(context, config, callbacks) {
      const onSuccess = callbacks.onSuccess;
      super.load(context, config, {
        ...callbacks,
        onSuccess: (response, stats, ctx, details) =>
          onSuccess({ ...response, url: context.url }, stats, ctx, details),
      });
    }
  };
}

/**
 * Konfiguration einer `Hls`-Instanz: alle Anfragen gehen über `toProxy`.
 * @param {{DefaultConfig: {loader: any}}} Hls die hls.js-Klasse
 * @param {(url: string) => string} toProxy Abbildung auf den Proxy
 */
export function hlsConfig(Hls, toProxy) {
  return {
    lowLatencyMode: false,
    capLevelToPlayerSize: true,
    maxBufferLength: 10,
    // Speicher begrenzen (Standard: Rückpuffer unbegrenzt, bis 60 MB Vorpuffer je Stream).
    maxMaxBufferLength: 20,
    maxBufferSize: 20 * 1000 * 1000,
    backBufferLength: 10,
    // Kein Worker je Kachel: spart Speicher im Renderer; die CPU-Reserve reicht (tools/measure.ps1).
    enableWorker: false,
    liveSyncDurationCount: 3,
    loader: originalUrlLoader(Hls.DefaultConfig.loader),
    xhrSetup: (xhr, url) => xhr.open('GET', toProxy(url), true),
  };
}

const CODEC_DETAILS = new Set([
  'manifestIncompatibleCodecsError',
  'bufferIncompatibleCodecsError',
  'bufferAddCodecError',
]);

/**
 * Kurzer Grund für `tile.state` aus den Daten eines fatalen `Hls.Events.ERROR`,
 * etwa `http 404`, `timeout`, `codec` oder ein Kurzgrund des Proxys (`dns`, `tls`, `connect`, …).
 * @param {{type?: string, details?: string, response?: {code?: number}, networkDetails?: {getResponseHeader?: (name: string) => string|null}}} data
 * @returns {string}
 */
export function errorReason(data) {
  const details = data?.details ?? '';
  if (CODEC_DETAILS.has(details)) return 'codec';

  let proxyError = null;
  try {
    proxyError = data?.networkDetails?.getResponseHeader?.('X-Cctv-Error') ?? null;
  } catch {
    proxyError = null;
  }
  if (proxyError) return proxyError;

  const code = data?.response?.code;
  if (typeof code === 'number' && code > 0) return `http ${code}`;
  if (/timeout/i.test(details)) return 'timeout';
  if (data?.type === 'networkError') return 'network';
  if (data?.type === 'mediaError') return 'media';
  return details || 'error';
}
