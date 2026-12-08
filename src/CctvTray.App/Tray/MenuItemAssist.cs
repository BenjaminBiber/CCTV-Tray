using System.Windows;

namespace CctvTray.App.Tray;

/// <summary>
/// Angehängte Eigenschaften für Menüeinträge im Retro-Stil.
/// </summary>
public static class MenuItemAssist
{
    /// <summary>
    /// Kennzeichnet einen abhakbaren Eintrag als Teil einer Auswahlgruppe: Das Template zeigt dann einen Punkt statt eines Häkchens.
    /// </summary>
    public static readonly DependencyProperty IsRadioProperty = DependencyProperty.RegisterAttached(
        "IsRadio", typeof(bool), typeof(MenuItemAssist), new PropertyMetadata(false));

    /// <summary>Liest <see cref="IsRadioProperty"/>.</summary>
    /// <param name="element">Menüeintrag.</param>
    /// <returns><c>true</c>, wenn der Eintrag einen Punkt statt eines Häkchens zeigt.</returns>
    public static bool GetIsRadio(DependencyObject element) => (bool)element.GetValue(IsRadioProperty);

    /// <summary>Setzt <see cref="IsRadioProperty"/>.</summary>
    /// <param name="element">Menüeintrag.</param>
    /// <param name="value">Neuer Wert.</param>
    public static void SetIsRadio(DependencyObject element, bool value) => element.SetValue(IsRadioProperty, value);
}
