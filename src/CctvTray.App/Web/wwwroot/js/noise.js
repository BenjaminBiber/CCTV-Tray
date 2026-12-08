// Gemeinsames Schneerauschen für alle Kacheln ohne Bild (research.md › R3).
// Ein Generator erzeugt 160×90 Zufallspixel bei ~20 fps und zeichnet sie in jede abonnierte
// Canvas; er läuft nur, solange mindestens eine Canvas abonniert und das Flyout sichtbar ist.

export const WIDTH = 160;
export const HEIGHT = 90;
export const FRAME_MS = 50;

/**
 * Erzeugt einen Generator. Uhr und Zufall kommen von außen, damit er ohne Browser testbar ist.
 * @param {{setInterval?: typeof setInterval, clearInterval?: typeof clearInterval, random?: () => number,
 *          createImageData?: (width: number, height: number) => {data: Uint8ClampedArray}}} [deps]
 */
export function createNoise(deps = {}) {
  const {
    setInterval: every = globalThis.setInterval.bind(globalThis),
    clearInterval: cancel = globalThis.clearInterval.bind(globalThis),
    random = Math.random,
    createImageData = (width, height) => new ImageData(width, height),
  } = deps;

  /** @type {Map<HTMLCanvasElement, CanvasRenderingContext2D | null>} */
  const canvases = new Map();
  let visible = true;
  let timer = null;
  let image = null;

  function render() {
    image ??= createImageData(WIDTH, HEIGHT);
    const data = image.data;
    for (let i = 0; i < data.length; i += 4) {
      const value = (random() * 255) | 0;
      data[i] = value;
      data[i + 1] = value;
      data[i + 2] = value;
      data[i + 3] = 255;
    }
    for (const context of canvases.values()) context?.putImageData(image, 0, 0);
  }

  function update() {
    const shouldRun = visible && canvases.size > 0;
    if (shouldRun && timer === null) {
      render();
      timer = every(render, FRAME_MS);
    } else if (!shouldRun && timer !== null) {
      cancel(timer);
      timer = null;
    }
  }

  /**
   * Zeichnet das Rauschen in die Canvas, bis die zurückgegebene Funktion aufgerufen wird.
   * @param {HTMLCanvasElement} canvas
   * @returns {() => void} beendet das Abonnement (mehrfacher Aufruf ist unschädlich)
   */
  function subscribe(canvas) {
    if (!canvases.has(canvas)) {
      canvas.width = WIDTH;
      canvas.height = HEIGHT;
      canvases.set(canvas, canvas.getContext('2d'));
      update();
    }
    return () => {
      if (canvases.delete(canvas)) update();
    };
  }

  /**
   * Pausiert das Rauschen, solange das Flyout unsichtbar ist.
   * @param {boolean} value
   */
  function setVisible(value) {
    visible = Boolean(value);
    update();
  }

  return {
    subscribe,
    setVisible,
    /** Ob der Generator gerade zeichnet. */
    get running() { return timer !== null; },
  };
}

let shared = null;

/** Der gemeinsame Generator der Seite (wird beim ersten Zugriff erzeugt). */
export function sharedNoise() {
  shared ??= createNoise();
  return shared;
}

/** Abonniert den gemeinsamen Generator für eine Canvas; liefert die Abmeldung. */
export const subscribe = (canvas) => sharedNoise().subscribe(canvas);

/** Pausiert oder startet den gemeinsamen Generator je nach Sichtbarkeit des Flyouts. */
export const setVisible = (value) => sharedNoise().setVisible(value);
