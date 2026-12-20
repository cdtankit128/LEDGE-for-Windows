namespace Ledge.Core.Services;

using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

public sealed class FullScreenDetector : IDisposable
{
    private readonly Timer _timer;
    private readonly WinEventDelegate? _winEventDelegate;
    private readonly IntPtr _hookForeground;
    private readonly IntPtr _hookLocation;
    private bool _isFullScreen;
    private bool _isDesktopForeground = true;
    private bool _disposed;

    public event Action<bool>? FullScreenChanged;
    public event Action<bool>? DesktopForegroundChanged;

    public bool IsFullScreen => _isFullScreen;
    public bool IsDesktopForeground => _isDesktopForeground;
    public bool KeepVisibleInBorderlessFullScreen { get; set; }

    public FullScreenDetector(int pollingIntervalMs = 50)
    {
        // 1. Polling fallback at low interval (50ms, zero initial delay)
        _timer = new Timer(CheckState, null, 0, pollingIntervalMs);

        // 2. Win32 Event Hook for instant zero-latency foreground & window state changes
        try
        {
            _winEventDelegate = new WinEventDelegate(WinEventProc);
            _hookForeground = SetWinEventHook(
                EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero, _winEventDelegate, 0, 0,
                WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);

            _hookLocation = SetWinEventHook(
                EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_LOCATIONCHANGE,
                IntPtr.Zero, _winEventDelegate, 0, 0,
                WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
        }
        catch
        {
            // Fallback to timer
        }
    }

    private void WinEventProc(IntPtr hWinEventHook, uint eventType, IntPtr hWnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        if (_disposed) return;
        TriggerCheck();
    }

    private void CheckState(object? state)
    {
        if (_disposed) return;
        TriggerCheck();
    }

    private void TriggerCheck()
    {
        var (fullScreen, desktop) = EvaluateForeground(KeepVisibleInBorderlessFullScreen);

        if (desktop != _isDesktopForeground)
        {
            _isDesktopForeground = desktop;
            DesktopForegroundChanged?.Invoke(desktop);
        }

        if (fullScreen != _isFullScreen)
        {
            _isFullScreen = fullScreen;
            FullScreenChanged?.Invoke(fullScreen);
        }
    }

    public static (bool IsFullScreen, bool IsDesktop) EvaluateForeground(bool keepVisibleInBorderless = false)
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return (false, true);

        IntPtr desktop = GetDesktopWindow();
        IntPtr shell = GetShellWindow();
        if (fg == desktop || fg == shell) return (false, true);

        var sb = new StringBuilder(256);
        GetClassName(fg, sb, sb.Capacity);
        string className = sb.ToString();

        if (className is "Progman" or "WorkerW" or "#32768" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
        {
            return (false, true);
        }

        // Check if owning process is explorer.exe (Desktop, Taskbar, Start menu, Desktop menus)
        GetWindowThreadProcessId(fg, out uint pid);
        if (pid > 0)
        {
            try
            {
                using var proc = System.Diagnostics.Process.GetProcessById((int)pid);
                if (proc.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase))
                {
                    // CabinetWClass is standard file explorer folder window
                    if (className != "CabinetWClass")
                    {
                        return (false, true);
                    }
                }
            }
            catch { }
        }

        // 1. Check Shell Notification State for DirectX Fullscreen / Presentations
        try
        {
            if (SHQueryUserNotificationState(out var state) == 0)
            {
                if (state is QueryUserNotificationState.QUNS_RUNNING_D3D_FULL_SCREEN
                    or QueryUserNotificationState.QUNS_PRESENTATION_MODE)
                {
                    return (true, false);
                }
            }
        }
        catch { }

        if (!GetWindowRect(fg, out RECT rect))
        {
            return (false, false);
        }

        // 2. Query target monitor rect (supports multi-monitor setups)
        RECT screenRect = new RECT { Left = 0, Top = 0, Right = GetSystemMetrics(SM_CXSCREEN), Bottom = GetSystemMetrics(SM_CYSCREEN) };
        try
        {
            IntPtr hMon = MonitorFromWindow(fg, MONITOR_DEFAULTTOPRIMARY);
            if (hMon != IntPtr.Zero)
            {
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (GetMonitorInfo(hMon, ref mi))
                {
                    screenRect = mi.rcMonitor;
                }
            }
        }
        catch { }

        // Check window style: regular windows with titlebars (WS_CAPTION) like Antigravity,
        // browsers, or code editors are NOT borderless fullscreen games or F11 videos!
        int style = (int)GetWindowLongPtr(fg, GWL_STYLE);
        bool hasCaption = (style & WS_CAPTION) == WS_CAPTION;

        if (hasCaption)
        {
            // Regular maximized or windowed app
            return (false, false);
        }

        // True borderless fullscreen: covers entire monitor without standard window caption
        bool coversEntireScreen = rect.Left <= screenRect.Left &&
                                  rect.Top <= screenRect.Top &&
                                  rect.Right >= screenRect.Right &&
                                  rect.Bottom >= screenRect.Bottom;

        if (coversEntireScreen && keepVisibleInBorderless)
        {
            return (false, false);
        }

        return (coversEntireScreen, false);
    }

    public static bool CheckIsForegroundFullScreen()
    {
        return EvaluateForeground().IsFullScreen;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    private const uint MONITOR_DEFAULTTOPRIMARY = 0x00000001;

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    private enum QueryUserNotificationState
    {
        QUNS_NOT_PRESENT = 1,
        QUNS_BUSY = 2,
        QUNS_RUNNING_D3D_FULL_SCREEN = 3,
        QUNS_PRESENTATION_MODE = 4,
        QUNS_ACCEPTS_NOTIFICATIONS = 5,
        QUNS_QUIET_TIME = 6,
        QUNS_APP = 7
    }

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out QueryUserNotificationState pquns);

    private const int SM_CXSCREEN = 0;
    private const int SM_CYSCREEN = 1;
    private const int GWL_STYLE = -16;
    private const int WS_CAPTION = 0x00C00000;

    private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    private const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
    private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    private const uint WINEVENT_SKIPOWNPROCESS = 0x0002;

    private delegate void WinEventDelegate(
        IntPtr hWinEventHook, uint eventType, IntPtr hWnd,
        int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWinEventHook(
        uint eventMin, uint eventMax, IntPtr hmodWinEventProc,
        WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool UnhookWinEvent(IntPtr hWinEventHook);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetDesktopWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    private static extern IntPtr GetWindowLong32(IntPtr hWnd, int nIndex);

    public static IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex)
    {
        return IntPtr.Size == 8 ? GetWindowLongPtr64(hWnd, nIndex) : GetWindowLong32(hWnd, nIndex);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_hookForeground != IntPtr.Zero)
        {
            UnhookWinEvent(_hookForeground);
        }
        if (_hookLocation != IntPtr.Zero)
        {
            UnhookWinEvent(_hookLocation);
        }

        _timer.Dispose();
    }
}
