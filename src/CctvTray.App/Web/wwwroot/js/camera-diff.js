// Abgleich zweier `config`-Kameralisten (contracts/webview-bridge.md › config):
// Kacheln unveränderter Kameras (gleiche `id` und `streamUrl`) bleiben bestehen und laufen weiter.

const keyOf = (camera) => `${camera.id}\n${camera.streamUrl}`;

/**
 * Vergleicht die bisherigen mit den neuen Kameras.
 * @template T
 * @param {{id: string, streamUrl: string}[]} previous bisherige Kameras
 * @param {T[]} next neue Kameras (`{channel, id, name, streamUrl}`)
 * @returns {{keep: {previous: object, next: T}[], add: T[], remove: object[]}}
 *   `keep` behält die Kachel (Kanal oder Name können sich geändert haben),
 *   `add` braucht eine neue Kachel, `remove` wird abgebaut
 */
export function diffCameras(previous, next) {
  const old = new Map(previous.map((camera) => [keyOf(camera), camera]));
  const keep = [];
  const add = [];
  for (const camera of next) {
    const key = keyOf(camera);
    const match = old.get(key);
    if (match) {
      keep.push({ previous: match, next: camera });
      old.delete(key);
    } else {
      add.push(camera);
    }
  }
  return { keep, add, remove: [...old.values()] };
}
