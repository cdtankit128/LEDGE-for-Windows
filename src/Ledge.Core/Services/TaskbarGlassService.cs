namespace Ledge.Core.Services;

using System;
using System.Runtime.InteropServices;
using System.Threading;

public sealed class TaskbarGlassService : IDisposable
{
    private bool _isEnabled;

    public bool IsEnabled => _isEnabled;

    public void SetTaskbarGlass(bool enable)
    {
        _isEnabled = enable;
        if (!enable)
        {
            RestoreOriginalTaskbar();
        }
    }

    public static void RestoreOriginalTaskbar()
    {
        try
        {
            IntPtr primaryTray = FindWindow("Shell_TrayWnd", null);
            if (primaryTray == IntPtr.Zero)
            {
                try
                {
                    IntPtr hDesk = OpenDesktop("Default", 0, false, 0x01FF);
                    if (hDesk != IntPtr.Zero)
                    {
                        SetThreadDesktop(hDesk);
                        primaryTray = FindWindow("Shell_TrayWnd", null);
                    }
                }
                catch { }
            }

            if (primaryTray != IntPtr.Zero)
            {
                RestoreTray(primaryTray);
            }

            IntPtr secondaryTray = FindWindow("Shell_SecondaryTrayWnd", null);
            while (secondaryTray != IntPtr.Zero)
            {
                RestoreTray(secondaryTray);
                secondaryTray = FindWindowEx(IntPtr.Zero, secondaryTray, "Shell_SecondaryTrayWnd", null);
            }
        }
        catch { }
    }

    private static void RestoreTray(IntPtr trayHWnd)
    {
        try
        {
            // 1. Reset AccentPolicy to disabled
            var policy = new AccentPolicy { AccentState = 0, AccentFlags = 0, GradientColor = 0, AnimationId = 0 };
            int sz = Marshal.SizeOf(policy);
            IntPtr p = Marshal.AllocHGlobal(sz);
            try
            {
                Marshal.StructureToPtr(policy, p, false);
                var data = new WindowCompositionAttributeData { Attribute = 19, Data = p, SizeOfData = sz };
                SetWindowCompositionAttribute(trayHWnd, ref data);
            }
            finally
            {
                Marshal.FreeHGlobal(p);
            }

            // 2. Remove layered style from Shell_TrayWnd
            long exTray = GetWindowLongPtr(trayHWnd, GWL_EXSTYLE).ToInt64();
            SetWindowLongPtr(trayHWnd, GWL_EXSTYLE, new IntPtr(exTray & ~WS_EX_LAYERED));

            // 3. Restore DesktopWindowContentBridge to opaque default
            IntPtr bridge = FindWindowEx(trayHWnd, IntPtr.Zero, "Windows.UI.Composition.DesktopWindowContentBridge", null);
            if (bridge != IntPtr.Zero)
            {
                SetLayeredWindowAttributes(bridge, 0, 255, LWA_ALPHA);
                long ex = GetWindowLongPtr(bridge, GWL_EXSTYLE).ToInt64();
                SetWindowLongPtr(bridge, GWL_EXSTYLE, new IntPtr(ex & ~WS_EX_LAYERED));
            }
        }
        catch { }
    }

    public void Dispose()
    {
        if (_isEnabled)
        {
            RestoreOriginalTaskbar();
            _isEnabled = false;
        }
    }

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_LAYERED = 0x00080000;
    private const uint LWA_ALPHA = 0x00000002;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    private static extern IntPtr GetWindowLong32(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    private static extern IntPtr SetWindowLong32(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    private static IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex)
    {
        return IntPtr.Size == 8 ? GetWindowLongPtr64(hWnd, nIndex) : GetWindowLong32(hWnd, nIndex);
    }

    private static IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong)
    {
        return IntPtr.Size == 8 ? SetWindowLongPtr64(hWnd, nIndex, dwNewLong) : SetWindowLong32(hWnd, nIndex, dwNewLong);
    }

    [DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public int AccentState;
        public int AccentFlags;
        public int GradientColor;
        public int AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowCompositionAttributeData
    {
        public int Attribute;
        public IntPtr Data;
        public int SizeOfData;
    }

    [DllImport("user32.dll")]
    private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr FindWindow(string lpClassName, string? lpWindowName);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr FindWindowEx(IntPtr parentHandle, IntPtr childAfter, string className, string? windowTitle);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr OpenDesktop(string lpszDesktop, int dwFlags, bool fInherit, uint dwDesiredAccess);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetThreadDesktop(IntPtr hDesktop);
}
