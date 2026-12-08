using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace CctvTray.App.Platform;

/// <summary>
/// Windows-Job-Objekt mit <c>JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE</c>: Endet die App (auch per <c>Stop-Process -Force</c>),
/// schließt Windows das Handle und beendet alle zugeordneten Prozesse, etwa ffmpeg (specs/002 plan.md › Prozess-Lebensdauer).
/// </summary>
public sealed class JobObject : IDisposable
{
    private readonly SafeFileHandle _handle;

    /// <summary>Legt das Job-Objekt an.</summary>
    /// <exception cref="Win32Exception">Windows lehnt das Anlegen ab.</exception>
    public unsafe JobObject()
    {
        _handle = NativeMethods.CreateJobObject(0, 0);
        if (_handle.IsInvalid)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "CreateJobObject fehlgeschlagen");
        }

        var info = new NativeMethods.JobObjectExtendedLimitInformation
        {
            BasicLimitInformation = new NativeMethods.JobObjectBasicLimitInformation
            {
                LimitFlags = NativeMethods.JobObjectLimitKillOnJobClose,
            },
        };
        if (NativeMethods.SetInformationJobObject(
                _handle,
                NativeMethods.JobObjectExtendedLimitInformationClass,
                &info,
                (uint)sizeof(NativeMethods.JobObjectExtendedLimitInformation)) == 0)
        {
            var error = Marshal.GetLastPInvokeError();
            _handle.Dispose();
            throw new Win32Exception(error, "SetInformationJobObject fehlgeschlagen");
        }
    }

    /// <summary>Ordnet einen laufenden Prozess dem Job zu.</summary>
    /// <param name="process">Gestarteter Prozess.</param>
    /// <exception cref="Win32Exception">Windows lehnt die Zuordnung ab.</exception>
    public void Assign(Process process)
    {
        ArgumentNullException.ThrowIfNull(process);
        if (NativeMethods.AssignProcessToJobObject(_handle, process.SafeHandle) == 0)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "AssignProcessToJobObject fehlgeschlagen");
        }
    }

    /// <summary>Schließt das Handle; noch zugeordnete Prozesse werden dabei beendet.</summary>
    public void Dispose() => _handle.Dispose();
}
