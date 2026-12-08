// Bridge zwischen Web-Oberfläche und Host (contracts/webview-bridge.md, research.md › R14).
// Nachrichten sind flache JSON-Objekte mit `v: 1` und `type`. Das Gegenstück in C# ist
// BridgeDispatcher (CctvTray.App.Web) mit den Nachrichten aus CctvTray.Core.Bridge.

export const VERSION = 1;

/**
 * Erzeugt eine Bridge über einen Transport mit `postMessage(obj)` und
 * `addEventListener('message', listener)` (in der WebView: `window.chrome.webview`).
 * Ohne Transport (z. B. im Browser oder in Tests) wird nichts gesendet.
 * @param {{ postMessage(message: object): void, addEventListener(type: string, listener: (event: { data: unknown }) => void): void } | undefined} transport
 */
export function createBridge(transport) {
  /** @type {Map<string, Set<(message: object) => void>>} */
  const handlers = new Map();

  /**
   * Verteilt eine Nachricht des Hosts an die Handler ihres Typs. Nachrichten ohne `type`,
   * mit anderer Version oder ohne Handler werden ignoriert.
   * @param {unknown} message
   * @returns {boolean} ob mindestens ein Handler aufgerufen wurde
   */
  function dispatch(message) {
    if (message === null || typeof message !== 'object') return false;
    const { type, v } = /** @type {{ type?: unknown, v?: unknown }} */ (message);
    if (typeof type !== 'string' || v !== VERSION) return false;
    const set = handlers.get(type);
    if (!set || set.size === 0) return false;
    for (const handler of [...set]) {
      try {
        handler(message);
      } catch (error) {
        send('log', {
          level: 'error',
          message: `Bridge-Handler für ${type} fehlgeschlagen: ${error?.message ?? error}`,
          stack: error?.stack,
        });
      }
    }
    return true;
  }

  /**
   * Sendet eine Nachricht an den Host.
   * @param {string} type Nachrichtentyp, etwa `ready` oder `tile.state`
   * @param {object} [payload] Felder der Nachricht
   * @returns {boolean} ob ein Transport vorhanden war
   */
  function send(type, payload = {}) {
    if (typeof type !== 'string' || type.length === 0) {
      throw new TypeError('type muss ein nicht leerer String sein.');
    }
    if (!transport) return false;
    transport.postMessage({ ...payload, v: VERSION, type });
    return true;
  }

  /**
   * Registriert einen Handler für einen Nachrichtentyp des Hosts.
   * @param {string} type
   * @param {(message: object) => void} handler erhält die ganze Nachricht
   * @returns {() => void} meldet den Handler wieder ab
   */
  function on(type, handler) {
    if (typeof handler !== 'function') throw new TypeError('handler muss eine Funktion sein.');
    let set = handlers.get(type);
    if (!set) {
      set = new Set();
      handlers.set(type, set);
    }
    set.add(handler);
    return () => set.delete(handler);
  }

  transport?.addEventListener('message', (event) => dispatch(event.data));
  return { send, on, dispatch };
}

const bridge = createBridge(globalThis.chrome?.webview);

/** Sendet eine Nachricht an den Host. */
export const send = bridge.send;

/** Registriert einen Handler für einen Nachrichtentyp des Hosts. */
export const on = bridge.on;
