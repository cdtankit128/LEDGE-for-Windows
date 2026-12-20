namespace Ledge.App.Services;

using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;

public sealed class SystemTrayService : IDisposable
{
    private const int WM_USER = 0x0400;
    public const int WM_TRAYICON = WM_USER + 101;

    private const int NIM_ADD = 0x00000000;
    private const int NIM_MODIFY = 0x00000001;
    private const int NIM_DELETE = 0x00000002;

    private const int NIF_MESSAGE = 0x00000001;
    private const int NIF_ICON = 0x00000002;
    private const int NIF_TIP = 0x00000004;

    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_RBUTTONUP = 0x0205;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public int uID;
        public int uFlags;
        public int uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
        public int dwState;
        public int dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;
        public int uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;
        public int dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(int dwMessage, ref NOTIFYICONDATA lpData);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr LoadIcon(IntPtr hInstance, IntPtr lpIconName);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    private IntPtr _hWnd;
    private bool _isCreated;
    private readonly ContextMenu _contextMenu;

    public event Action? ToggleExpandRequested;
    public event Action? OpenSettingsRequested;
    public event Action? TogglePinRequested;
    public event Action? ReconnectAudioRequested;
    public event Action? ExitRequested;

    public SystemTrayService()
    {
        _contextMenu = new ContextMenu();
        BuildContextMenu();
    }

    private void BuildContextMenu()
    {
        var showItem = new MenuItem { Header = "Show / Expand Ledge" };
        showItem.Click += (s, e) => ToggleExpandRequested?.Invoke();

        var pinItem = new MenuItem { Header = "📌 Pin Overlay" };
        pinItem.Click += (s, e) => TogglePinRequested?.Invoke();

        var settingsItem = new MenuItem { Header = "⚙️ Settings..." };
        settingsItem.Click += (s, e) => OpenSettingsRequested?.Invoke();

        var reconnectItem = new MenuItem { Header = "🔄 Reconnect Audio" };
        reconnectItem.Click += (s, e) => ReconnectAudioRequested?.Invoke();

        var exitItem = new MenuItem { Header = "❌ Exit Ledge" };
        exitItem.Click += (s, e) => ExitRequested?.Invoke();

        _contextMenu.Items.Add(showItem);
        _contextMenu.Items.Add(pinItem);
        _contextMenu.Items.Add(new Separator());
        _contextMenu.Items.Add(settingsItem);
        _contextMenu.Items.Add(reconnectItem);
        _contextMenu.Items.Add(new Separator());
        _contextMenu.Items.Add(exitItem);
    }

    public void Initialize(IntPtr hWnd)
    {
        if (_isCreated || hWnd == IntPtr.Zero) return;
        _hWnd = hWnd;

        try
        {
            // Use standard application icon (IDI_APPLICATION = 32512)
            IntPtr hIcon = LoadIcon(IntPtr.Zero, new IntPtr(32512));

            var nid = new NOTIFYICONDATA
            {
                cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
                hWnd = _hWnd,
                uID = 1001,
                uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
                uCallbackMessage = WM_TRAYICON,
                hIcon = hIcon,
                szTip = "Ledge — Dynamic Desktop Overlay"
            };

            _isCreated = Shell_NotifyIcon(NIM_ADD, ref nid);
        }
        catch { }
    }

    public void HandleTrayMessage(int lParam)
    {
        if (lParam == WM_LBUTTONUP)
        {
            ToggleExpandRequested?.Invoke();
        }
        else if (lParam == WM_RBUTTONUP)
        {
            if (_hWnd != IntPtr.Zero)
            {
                SetForegroundWindow(_hWnd);
            }
            _contextMenu.IsOpen = true;
        }
    }

    public void Dispose()
    {
        if (!_isCreated || _hWnd == IntPtr.Zero) return;

        try
        {
            var nid = new NOTIFYICONDATA
            {
                cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
                hWnd = _hWnd,
                uID = 1001
            };
            Shell_NotifyIcon(NIM_DELETE, ref nid);
        }
        catch { }

        _isCreated = false;
        _hWnd = IntPtr.Zero;
    }
}
