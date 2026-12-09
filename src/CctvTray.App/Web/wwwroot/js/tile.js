// Eine Kachel: Video mit eigener hls.js-Instanz, OSD, Overlay und Rauschen (research.md › R2, R7).
// Den Zustand führt der Reducer aus tile-state.js; diese Datei setzt nur seine Effekte um.

import { initialTile, reduce } from './tile-state.js';
import { channelLabel, timestamp, overlayText } from './osd-format.js';
import { hlsConfig, errorReason } from './hls-setup.js';
import { toProxy } from './proxy-url.js';

/**
 * @typedef {{channel: number, id: string, name: string, streamUrl: string}} BridgeCamera
 * @typedef {{
 *   Hls: any,
 *   send: (type: string, payload?: object) => void,
 *   noise: {subscribe(canvas: HTMLCanvasElement): () => void},
 *   playback?: {stallSeconds?: number, retrySeconds?: number},
 *   now?: () => number,
 * }} TileDeps
 */

function element(tag, className, text) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text !== undefined) node.textContent = text;
  return node;
}

/**
 * Erzeugt eine Kachel für eine Kamera. Sie startet erst mit `start()`.
 * @param {BridgeCamera} camera
 * @param {TileDeps} deps
 */
export function createTile(camera, deps) {
  const { Hls, send, noise } = deps;
  const now = deps.now ?? (() => performance.now());
  let current = { ...camera };
  let state = initialTile(deps.playback);
  let hls = null;
  let frameRequest = null;
  let unsubscribeNoise = null;
  let reason = undefined;

  const root = element('div', 'tile');
  root.dataset.channel = String(current.channel);
  const video = element('video', 'tile-video');
  video.muted = true;
  video.playsInline = true;
  video.autoplay = true;
  video.setAttribute('muted', '');
  video.setAttribute('playsinline', '');
  const snow = element('canvas', 'tile-noise');
  const overlay = element('div', 'tile-overlay');
  const osd = element('div', 'osd');
  const label = element('div', 'osd-channel', channelLabel(current.channel, current.name));
  const clock = element('div', 'osd-clock', timestamp(new Date()));
  const rec = element('div', 'osd-rec', '● REC');
  const status = element('div', 'osd-status');
  status.append(element('div', 'osd-motion', 'MOTION'), element('div', 'osd-seq', 'SEQ'), element('div', 'osd-audio', 'AUDIO ON'));
  osd.append(label, clock, rec, status);
  const flash = element('div', 'tile-flash');
  const notice = element('div', 'tile-notice');
  root.append(video, snow, overlay, osd, flash, notice);
  let noticeTimer = null;

  const log = (level, message) => send('log', { level, message: `${channelLabel(current.channel, current.name)}: ${message}` });

  function render() {
    root.dataset.state = state.status;
    const text = overlayText(state.status);
    overlay.textContent = text ?? '';
    const showNoise = state.status === 'connecting' || state.status === 'nosignal';
    if (showNoise && !unsubscribeNoise) unsubscribeNoise = noise.subscribe(snow);
    if (!showNoise && unsubscribeNoise) {
      unsubscribeNoise();
      unsubscribeNoise = null;
    }
  }

  function watchFrames() {
    if (typeof video.requestVideoFrameCallback !== 'function') return;
    const onFrame = () => {
      frameRequest = video.requestVideoFrameCallback(onFrame);
      dispatch({ type: state.status === 'connecting' ? 'firstFrame' : 'frame' });
    };
    frameRequest = video.requestVideoFrameCallback(onFrame);
  }

  function startHls() {
    if (!Hls?.isSupported?.()) {
      queueMicrotask(() => dispatch({ type: 'fatalError' }, 'mse'));
      return;
    }
    const instance = new Hls(hlsConfig(Hls, toProxy));
    hls = instance;
    instance.on(Hls.Events.ERROR, (_, data) => {
      if (hls !== instance || !data?.fatal) return;
      dispatch({ type: 'fatalError' }, errorReason(data));
    });
    instance.on(Hls.Events.MANIFEST_PARSED, () => {
      video.play().catch(() => { /* Autoplay ist stumm erlaubt; Fehler zeigt der Watchdog. */ });
    });
    instance.loadSource(current.streamUrl);
    instance.attachMedia(video);
    watchFrames();
  }

  function destroyHls() {
    if (frameRequest !== null && typeof video.cancelVideoFrameCallback === 'function') {
      video.cancelVideoFrameCallback(frameRequest);
    }
    frameRequest = null;
    const instance = hls;
    hls = null;
    instance?.destroy();
    video.removeAttribute('src');
    video.load();
  }

  function reasonFor(previous, event, given) {
    if (given) return given;
    if (event.type === 'tick' && previous === 'connecting') return 'timeout';
    if (event.type === 'tick' && previous === 'live') return 'stall';
    return undefined;
  }

  /**
   * Wendet ein Ereignis an, setzt die Effekte um und meldet Zustandswechsel an den Host.
   * @param {{type: string}} event
   * @param {string} [givenReason] Grund bei `fatalError`
   */
  function dispatch(event, givenReason) {
    const previous = state.status;
    const result = reduce(state, event, now());
    state = result.state;
    for (const effect of result.effects) {
      if (effect === 'destroyHls') destroyHls();
      else if (effect === 'startHls') startHls();
    }
    if (state.status === previous) return;

    reason = state.status === 'nosignal' ? reasonFor(previous, event, givenReason) : undefined;
    if (state.status === 'nosignal') {
      log('warn', `NO SIGNAL (${reason ?? 'unknown'}), retry in ${state.retrySeconds} s`);
    } else if (state.status === 'connecting' && previous === 'nosignal') {
      log('info', `retry (${event.type === 'resume' ? 'resume' : 'timer'})`);
    }
    render();
    const payload = { channel: current.channel, cameraId: current.id, state: state.status };
    if (reason) payload.reason = reason;
    send('tile.state', payload);
  }

  render();

  return {
    /** Wurzelelement für das Raster. */
    element: root,
    /** Aktueller Zustand: `idle`, `connecting`, `live` oder `nosignal`. */
    get state() { return state.status; },
    /** Grund des letzten `nosignal`. */
    get reason() { return reason; },
    /** Kamera der Kachel. */
    get camera() { return current; },
    /** Beginnt zu verbinden (`streams.start`). */
    start() { dispatch({ type: 'start' }); },
    /** Stoppt den Stream (`streams.stop`). */
    stop() { dispatch({ type: 'stop' }); },
    /** Sofortiger Neuversuch, wenn die Kachel kein Signal hat (`network.resume`). */
    retryNow() { dispatch({ type: 'resume' }); },
    /**
     * Sekundentakt: OSD-Uhr und Zeitgrenzen (Verbindungs-Timeout, Stall, Neuversuch).
     * @param {Date} date Ortszeit für das OSD
     */
    tick(date) {
      clock.textContent = timestamp(date);
      dispatch({ type: 'tick' });
    },
    /**
     * Nach einer Pause der Uhr (Flyout unsichtbar) die Stall-Erkennung neu beginnen,
     * damit die Pause nicht als fehlende Frames zählt.
     */
    resumeWatchdog() {
      if (state.status === 'live') state = { ...state, lastFrameAt: now() };
    },
    /**
     * Übernimmt Kanal, Name und Zeiten aus einer neuen `config`, ohne den Stream neu zu starten.
     * @param {BridgeCamera} camera gleiche `id` und `streamUrl`
     * @param {{stallSeconds?: number, retrySeconds?: number}} [playback]
     */
    update(camera, playback) {
      current = { ...camera };
      root.dataset.channel = String(current.channel);
      label.textContent = channelLabel(current.channel, current.name);
      if (playback) {
        const defaults = initialTile(playback);
        state = { ...state, stallSeconds: defaults.stallSeconds, retrySeconds: defaults.retrySeconds };
      }
    },
    /**
     * Schaltet den Ton dieser Kachel; nur die fokussierte Kamera der Einzelansicht ist laut (FR-013).
     * @param {boolean} on
     */
    setAudio(on) {
      video.muted = !on;
      if (on) video.removeAttribute('muted');
      else video.setAttribute('muted', '');
      root.classList.toggle('audio-on', on);
    },
    /**
     * Zeigt `SEQ` im OSD, solange der Sequencer auf dieser Kachel läuft.
     * @param {boolean} on
     */
    setSequencer(on) {
      root.classList.toggle('seq-on', on);
    },
    /** Video-Element für den Snapshot. */
    get video() { return video; },
    /**
     * Zeigt eine Meldung im Bild, optional mit kurzem Blitz.
     * @param {string} text
     * @param {number} durationMs
     * @param {boolean} [withFlash]
     */
    notify(text, durationMs, withFlash = false) {
      notice.textContent = text;
      root.classList.add('notice-on');
      clearTimeout(noticeTimer);
      noticeTimer = setTimeout(() => root.classList.remove('notice-on'), durationMs);
      if (withFlash) {
        flash.classList.remove('on');
        // Reflow startet die Animation bei schnell aufeinanderfolgenden Snapshots neu.
        void flash.offsetWidth;
        flash.classList.add('on');
      }
    },
    /** Baut die Kachel ab, ohne `tile.state` zu senden. */
    dispose() {
      clearTimeout(noticeTimer);
      if (hls) destroyHls();
      unsubscribeNoise?.();
      unsubscribeNoise = null;
      root.remove();
    },
  };
}
