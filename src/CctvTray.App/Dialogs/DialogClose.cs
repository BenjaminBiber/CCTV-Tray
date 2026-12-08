using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace CctvTray.App.Dialogs;

/// <summary>
/// Attached Behavior für Fenster, die per <c>Show()</c> statt <c>ShowDialog()</c> geöffnet werden:
/// <c>IsCancel</c> wirkt dort nicht, daher schließt <see cref="CloseOnCancelProperty"/> das Fenster per
/// <see cref="Window.Close"/> – bei Klick auf einen Knopf mit <c>IsCancel="True"</c> und bei Escape.
/// Es wird nichts gespeichert; ungespeicherte Änderungen im ViewModel verfallen mit dem Fenster.
/// </summary>
public static class DialogClose
{
    /// <summary>Schaltet das Verhalten für ein nicht-modal geöffnetes Fenster ein.</summary>
    public static readonly DependencyProperty CloseOnCancelProperty = DependencyProperty.RegisterAttached(
        "CloseOnCancel", typeof(bool), typeof(DialogClose), new PropertyMetadata(false, OnCloseOnCancelChanged));

    /// <summary>Liest <see cref="CloseOnCancelProperty"/>.</summary>
    /// <param name="window">Das Fenster.</param>
    /// <returns><c>true</c>, wenn das Verhalten aktiv ist.</returns>
    public static bool GetCloseOnCancel(Window window) => (bool)window.GetValue(CloseOnCancelProperty);

    /// <summary>Setzt <see cref="CloseOnCancelProperty"/>.</summary>
    /// <param name="window">Das Fenster.</param>
    /// <param name="value"><c>true</c> schaltet das Verhalten ein.</param>
    public static void SetCloseOnCancel(Window window, bool value) => window.SetValue(CloseOnCancelProperty, value);

    private static void OnCloseOnCancelChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not Window window)
        {
            return;
        }

        window.PreviewKeyDown -= OnPreviewKeyDown;
        window.RemoveHandler(ButtonBase.ClickEvent, (RoutedEventHandler)OnClick);
        if ((bool)e.NewValue)
        {
            window.PreviewKeyDown += OnPreviewKeyDown;
            window.AddHandler(ButtonBase.ClickEvent, (RoutedEventHandler)OnClick);
        }
    }

    private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !e.Handled && sender is Window window)
        {
            e.Handled = true;
            window.Close();
        }
    }

    private static void OnClick(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is Button { IsCancel: true } && sender is Window window)
        {
            window.Close();
        }
    }
}
