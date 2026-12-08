// Body-Klassen für die Darstellung (research.md › R3, data-model.md › AppearanceSettings).

const LOOKS = ['original', 'blackWhite', 'phosphorGreen'];

/**
 * Liefert die `<body>`-Klassen zu den Darstellungseinstellungen; fehlende Felder gelten als Standard.
 * @param {{colorLook?: string, osd?: boolean, scanlines?: boolean, curvature?: boolean, flicker?: boolean, switchGlitch?: boolean}} [appearance]
 * @returns {string[]}
 */
export function appearanceClasses(appearance = {}) {
  const {
    colorLook = 'original', osd = true, scanlines = true, curvature = true, flicker = true, switchGlitch = true,
  } = appearance ?? {};
  const look = LOOKS.includes(colorLook) ? colorLook : 'original';
  return [
    scanlines && 'fx-scanlines',
    curvature && 'fx-curvature',
    flicker && 'fx-flicker',
    osd && 'fx-osd',
    switchGlitch && 'fx-glitch',
    `look-${look}`,
  ].filter(Boolean);
}

/**
 * Setzt die Darstellungsklassen am Element und entfernt nicht mehr gültige; andere Klassen bleiben.
 * @param {{classList: DOMTokenList}} element in der Seite `document.body`
 * @param {Parameters<typeof appearanceClasses>[0]} appearance
 */
export function applyAppearance(element, appearance) {
  const wanted = new Set(appearanceClasses(appearance));
  for (const name of [...element.classList]) {
    if ((name.startsWith('fx-') || name.startsWith('look-')) && !wanted.has(name)) element.classList.remove(name);
  }
  for (const name of wanted) element.classList.add(name);
}
