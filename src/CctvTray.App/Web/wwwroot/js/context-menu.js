// HTML-Kontextmenü der Kacheln (contracts/ui-contract.md › Flyout – Maus).

/**
 * @typedef {{label: string, action: string, disabled?: boolean}} MenuItem
 * @typedef {{mode: 'grid' | 'single', audioOn: boolean, sequencer: boolean}} MenuView
 */

/**
 * Liefert die Einträge des Kacheln-Menüs für die aktuelle Ansicht. Snapshot ist nur aktiv,
 * wenn die Kachel `live` ist (`available.snapshot`).
 * @param {MenuView} view
 * @param {{snapshot?: boolean, sequencer?: boolean}} [available] Sequencer ist verfügbar, außer bei `false`
 * @returns {MenuItem[]}
 */
export function menuItems(view, available = {}) {
  const snapshot = { label: 'Snapshot', action: 'snapshot', disabled: !available.snapshot };
  if (view.mode === 'grid') {
    return [{ label: 'Einzelansicht', action: 'single' }, snapshot];
  }
  return [
    snapshot,
    { label: view.audioOn ? 'Ton aus' : 'Ton an', action: 'audio' },
    { label: view.sequencer ? 'Sequencer aus' : 'Sequencer an', action: 'sequencer', disabled: available.sequencer === false },
    { label: 'Zurück zum Raster', action: 'grid' },
  ];
}

/**
 * Erzeugt das Menü als Element in `parent`. Es schließt sich bei Klick daneben, Esc oder Auswahl.
 * @param {HTMLElement} parent
 * @param {(action: string, channel: number) => void} onAction
 */
export function createContextMenu(parent, onAction) {
  const menu = document.createElement('ul');
  menu.className = 'context-menu';
  menu.setAttribute('role', 'menu');
  menu.hidden = true;
  parent.append(menu);
  let channel = 0;

  function close() {
    menu.hidden = true;
    menu.replaceChildren();
  }

  /**
   * Öffnet das Menü an einer Position innerhalb von `parent`.
   * @param {number} x Client-Koordinate
   * @param {number} y Client-Koordinate
   * @param {number} forChannel Kanal der Kachel
   * @param {MenuItem[]} items
   */
  function open(x, y, forChannel, items) {
    channel = forChannel;
    menu.replaceChildren(...items.map((item) => {
      const entry = document.createElement('li');
      entry.setAttribute('role', 'menuitem');
      entry.textContent = item.label;
      entry.dataset.action = item.action;
      if (item.disabled) entry.setAttribute('aria-disabled', 'true');
      return entry;
    }));
    menu.hidden = false;
    const bounds = parent.getBoundingClientRect();
    const left = Math.min(x - bounds.left, bounds.width - menu.offsetWidth - 2);
    const top = Math.min(y - bounds.top, bounds.height - menu.offsetHeight - 2);
    menu.style.left = `${Math.max(0, left)}px`;
    menu.style.top = `${Math.max(0, top)}px`;
  }

  menu.addEventListener('click', (event) => {
    const entry = event.target instanceof Element ? event.target.closest('li') : null;
    if (!entry || entry.getAttribute('aria-disabled') === 'true') return;
    const action = entry.dataset.action;
    close();
    onAction(action, channel);
  });
  menu.addEventListener('dblclick', (event) => event.stopPropagation());
  document.addEventListener('pointerdown', (event) => {
    if (!menu.hidden && !menu.contains(/** @type {Node} */ (event.target))) close();
  }, true);
  document.addEventListener('keydown', (event) => {
    if (!menu.hidden && event.key === 'Escape') {
      event.preventDefault();
      close();
    }
  }, true);

  return {
    open,
    close,
    /** Ob das Menü offen ist. */
    get isOpen() { return !menu.hidden; },
  };
}
