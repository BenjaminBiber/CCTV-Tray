using System.Windows;
using System.Windows.Input;
using CctvTray.Core.Input;
using Microsoft.Win32;

namespace CctvTray.App.Dialogs;

/// <summary>Einstellungsdialog (contracts/ui-contract.md › Kontextmenü „Einstellungen…“).</summary>
public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _viewModel;

    /// <summary>
    /// Erzeugt den Dialog.
    /// </summary>
    /// <param name="viewModel">Daten des Dialogs.</param>
    public SettingsWindow(SettingsViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
        viewModel.Saved += (_, _) => Close();
    }

    private void OnHotkeyPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.Tab or Key.Escape or Key.Enter)
        {
            return;
        }

        e.Handled = true;
        var modifiers = HotkeyModifiers.None;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) modifiers |= HotkeyModifiers.Control;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) modifiers |= HotkeyModifiers.Alt;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) modifiers |= HotkeyModifiers.Shift;
        if (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin)) modifiers |= HotkeyModifiers.Win;

        if (HotkeyParser.TryCreate(modifiers, KeyInterop.VirtualKeyFromKey(key), out var hotkey))
        {
            _viewModel.Hotkey = hotkey.ToString();
        }
    }

    private void OnClearHotkey(object sender, RoutedEventArgs e) => _viewModel.Hotkey = "";

    private void OnBrowse(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Snapshot-Ordner wählen" };
        if (!string.IsNullOrWhiteSpace(_viewModel.SnapshotFolder))
        {
            dialog.InitialDirectory = _viewModel.SnapshotFolder;
        }

        if (dialog.ShowDialog(this) == true)
        {
            _viewModel.SnapshotFolder = dialog.FolderName;
        }
    }
}
