// Snapshot als Rohbild (research.md › R11): das aktuelle Videobild in voller Auflösung ohne Effekte und OSD.

/** Dauer von OSD-Meldung „SNAPSHOT SAVED/FAILED“ in Millisekunden. */
export const MESSAGE_MS = 2000;

/**
 * Ein Snapshot ist nur von einer Kachel im Zustand `live` möglich (FR-041).
 * @param {string | undefined} state Zustand der Kachel
 */
export function canSnapshot(state) {
  return state === 'live';
}

/**
 * OSD-Text zur Antwort des Hosts.
 * @param {'snapshot.saved' | 'snapshot.failed'} type
 */
export function snapshotMessage(type) {
  return type === 'snapshot.saved' ? 'SNAPSHOT SAVED' : 'SNAPSHOT FAILED';
}

/**
 * Entfernt das Präfix einer Data-URL und liefert nur die Base64-Daten.
 * @param {string} dataUrl z. B. `data:image/png;base64,iVBOR…`
 */
export function base64Of(dataUrl) {
  const comma = dataUrl.indexOf(',');
  return comma < 0 ? dataUrl : dataUrl.slice(comma + 1);
}

/**
 * Liest einen Blob als Base64.
 * @param {Blob} blob
 * @returns {Promise<string>}
 */
function blobToBase64(blob) {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(base64Of(String(reader.result)));
    reader.onerror = () => reject(reader.error ?? new Error('FileReader'));
    reader.readAsDataURL(blob);
  });
}

/**
 * Zeichnet das aktuelle Frame ungefiltert in voller Videoauflösung und liefert es als PNG.
 * Die Canvas hängt nicht im Dokument, CSS-Filter, Scanlines und OSD wirken also nicht.
 * @param {HTMLVideoElement} video
 * @param {() => HTMLCanvasElement} [createCanvas]
 * @returns {Promise<{pngBase64: string, width: number, height: number}>}
 */
export async function captureFrame(video, createCanvas = () => document.createElement('canvas')) {
  const width = video.videoWidth;
  const height = video.videoHeight;
  if (!width || !height) throw new Error('Kein Videobild vorhanden');
  const canvas = createCanvas();
  canvas.width = width;
  canvas.height = height;
  const context = canvas.getContext('2d');
  if (!context) throw new Error('Kein 2D-Kontext');
  context.filter = 'none';
  context.drawImage(video, 0, 0, width, height);
  const blob = await new Promise((resolve, reject) => {
    canvas.toBlob((result) => (result ? resolve(result) : reject(new Error('toBlob lieferte nichts'))), 'image/png');
  });
  return { pngBase64: await blobToBase64(blob), width, height };
}
