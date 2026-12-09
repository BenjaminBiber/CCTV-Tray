using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

[assembly: DisableRuntimeMarshalling]

namespace CctvTray.App.Platform;

/// <summary>Win32-Signaturen für Tray-Icon, Monitore, Taskleiste und Fensterplatzierung (research.md › R4).</summary>
internal static partial class NativeMethods
{
    /// <summary>Win32 <c>RECT</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    /// <summary>Win32 <c>NOTIFYICONIDENTIFIER</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct NotifyIconIdentifier
    {
        public uint CbSize;
        public nint HWnd;
        public uint UId;
        public Guid GuidItem;
    }

    /// <summary>Win32 <c>MONITORINFO</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct MonitorInfoNative
    {
        public uint CbSize;
        public Rect RcMonitor;
        public Rect RcWork;
        public uint DwFlags;
    }

    /// <summary>Win32 <c>APPBARDATA</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct AppBarData
    {
        public uint CbSize;
        public nint HWnd;
        public uint UCallbackMessage;
        public uint UEdge;
        public Rect Rc;
        public nint LParam;
    }

    internal const uint MonitorDefaultToNearest = 2;
    internal const uint MonitorDefaultToPrimary = 1;
    internal const int MdtEffectiveDpi = 0;
    internal const uint AbmGetState = 0x4;
    internal const uint AbmGetTaskbarPos = 0x5;
    internal const nint AbsAutoHide = 0x1;
    internal const int GwlExStyle = -20;
    internal const nint WsExToolWindow = 0x80;
    internal const nint WsExAppWindow = 0x40000;
    internal const uint SwpNoZOrder = 0x0004;
    internal const uint SwpNoActivate = 0x0010;

    internal const int WmNcHitTest = 0x0084;
    internal const int WmSizing = 0x0214;
    internal const int WmExitSizeMove = 0x0232;
    internal const int WmDpiChanged = 0x02E0;
    internal const int HtLeft = 10;
    internal const int HtTop = 12;
    internal const int HtTopLeft = 13;
    internal const int WmszLeft = 1;
    internal const int WmszTop = 3;
    internal const int WmszTopLeft = 4;

    [LibraryImport("user32.dll")]
    internal static partial nint GetShellWindow();

    [LibraryImport("user32.dll")]
    internal static partial nint MonitorFromWindow(nint hWnd, uint flags);

    [LibraryImport("shell32.dll")]
    internal static unsafe partial int Shell_NotifyIconGetRect(NotifyIconIdentifier* identifier, Rect* iconLocation);

    [LibraryImport("user32.dll")]
    internal static unsafe partial nint MonitorFromRect(Rect* rect, uint flags);

    [LibraryImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    internal static unsafe partial int GetMonitorInfo(nint monitor, MonitorInfoNative* info);

    [LibraryImport("shcore.dll")]
    internal static unsafe partial int GetDpiForMonitor(nint monitor, int dpiType, uint* dpiX, uint* dpiY);

    [LibraryImport("shell32.dll")]
    internal static unsafe partial nuint SHAppBarMessage(uint message, AppBarData* data);

    [LibraryImport("user32.dll", SetLastError = true)]
    internal static partial int SetWindowPos(nint hWnd, nint hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    [LibraryImport("user32.dll")]
    internal static partial int SetForegroundWindow(nint hWnd);

    [LibraryImport("user32.dll")]
    internal static partial nint GetForegroundWindow();

    /// <summary>Zustand „Benutzerbenachrichtigungen“ (Vollbild, Präsentation, Nicht stören).</summary>
    [LibraryImport("shell32.dll")]
    internal static partial int SHQueryUserNotificationState(out int state);

    [LibraryImport("user32.dll")]
    internal static unsafe partial int GetWindowRect(nint hWnd, Rect* rect);

    internal const int WmHotkey = 0x0312;
    internal const uint ModNoRepeat = 0x4000;

    [LibraryImport("user32.dll", SetLastError = true)]
    internal static partial int RegisterHotKey(nint hWnd, int id, uint modifiers, uint virtualKey);

    [LibraryImport("user32.dll", SetLastError = true)]
    internal static partial int UnregisterHotKey(nint hWnd, int id);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    internal static partial nint GetWindowLongPtr(nint hWnd, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    internal static partial nint SetWindowLongPtr(nint hWnd, int index, nint value);

    internal const int JobObjectExtendedLimitInformationClass = 9;
    internal const uint JobObjectLimitKillOnJobClose = 0x2000;

    /// <summary>Win32 <c>JOBOBJECT_BASIC_LIMIT_INFORMATION</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct JobObjectBasicLimitInformation
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public nuint MinimumWorkingSetSize;
        public nuint MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public nuint Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    /// <summary>Win32 <c>IO_COUNTERS</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct IoCounters
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    /// <summary>Win32 <c>JOBOBJECT_EXTENDED_LIMIT_INFORMATION</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct JobObjectExtendedLimitInformation
    {
        public JobObjectBasicLimitInformation BasicLimitInformation;
        public IoCounters IoInfo;
        public nuint ProcessMemoryLimit;
        public nuint JobMemoryLimit;
        public nuint PeakProcessMemoryUsed;
        public nuint PeakJobMemoryUsed;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateJobObjectW", SetLastError = true)]
    internal static partial Microsoft.Win32.SafeHandles.SafeFileHandle CreateJobObject(nint attributes, nint name);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static unsafe partial int SetInformationJobObject(Microsoft.Win32.SafeHandles.SafeFileHandle job, int infoClass, void* info, uint length);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial int AssignProcessToJobObject(Microsoft.Win32.SafeHandles.SafeFileHandle job, Microsoft.Win32.SafeHandles.SafeProcessHandle process);
}
