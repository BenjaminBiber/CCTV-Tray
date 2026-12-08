using System.IO;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace CctvTray.App.Platform;

/// <summary>
/// Autostart mit Windows über den Wert <c>CCTV Tray</c> unter <c>HKCU\…\Run</c> (research.md › R10).
/// Der Zustand wird nie gespeichert, sondern immer aus der Registry gelesen.
/// </summary>
public sealed class AutostartService
{
    /// <summary>Name des Run-Werts.</summary>
    public const string ValueName = "CCTV Tray";

    /// <summary>Argument, mit dem der Run-Key die App startet.</summary>
    public const string Argument = "--autostart";

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private readonly ILogger<AutostartService> _logger;

    /// <summary>
    /// Erzeugt den Dienst.
    /// </summary>
    /// <param name="logger">Logger.</param>
    public AutostartService(ILogger<AutostartService> logger) => _logger = logger;

    /// <summary>Ob der Run-Wert existiert.</summary>
    public bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is string;
        }
    }

    /// <summary>
    /// Setzt oder entfernt den Run-Wert.
    /// </summary>
    /// <param name="enabled">Gewünschter Zustand.</param>
    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (!enabled)
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
            _logger.LogInformation("Autostart aus");
            return;
        }

        var command = $"\"{ResolveLauncher()}\" {Argument}";
        key.SetValue(ValueName, command);
        _logger.LogInformation("Autostart an: {Command}", command);
    }

    /// <summary>
    /// Ermittelt die zu startende EXE: bei einer Velopack-Installation den Stub im Wurzelordner
    /// (<c>&lt;root&gt;\CCTVTray.exe</c> neben <c>current\</c>), der Updates übersteht; sonst die laufende EXE.
    /// </summary>
    private string ResolveLauncher()
    {
        var exe = Environment.ProcessPath ?? throw new InvalidOperationException("Pfad der laufenden EXE unbekannt.");
        var directory = Path.GetDirectoryName(exe)!;
        if (string.Equals(Path.GetFileName(directory), "current", StringComparison.OrdinalIgnoreCase))
        {
            var stub = Path.Combine(Path.GetDirectoryName(directory)!, Path.GetFileName(exe));
            if (File.Exists(stub))
            {
                return stub;
            }
        }

        _logger.LogInformation("Autostart: keine Velopack-Installation erkannt, verwende laufende EXE {Exe}", exe);
        return exe;
    }
}
