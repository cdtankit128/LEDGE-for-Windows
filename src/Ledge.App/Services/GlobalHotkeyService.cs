namespace Ledge.App.Services;

using System;
using System.Windows.Interop;
using Ledge.App.Interop;

public sealed class GlobalHotkeyService : IDisposable
{
    public const int HotkeyToggleExpandId = 9001;
    public const int HotkeyTogglePinId = 9002;
    public const int HotkeyOpenSettingsId = 9003;

    private IntPtr _hWnd;
    private bool _isRegistered;

    public event Action? ToggleExpandRequested;
    public event Action? TogglePinRequested;
    public event Action? OpenSettingsRequested;

    public void Register(IntPtr hWnd)
    {
        if (_isRegistered || hWnd == IntPtr.Zero) return;
        _hWnd = hWnd;

        // Win + Alt + L: 0x4C (VK_L = 76)
        NativeMethods.RegisterHotKey(_hWnd, HotkeyToggleExpandId, NativeMethods.MOD_WIN | NativeMethods.MOD_ALT | NativeMethods.MOD_NOREPEAT, 0x4C);

        // Win + Alt + P: 0x50 (VK_P = 80)
        NativeMethods.RegisterHotKey(_hWnd, HotkeyTogglePinId, NativeMethods.MOD_WIN | NativeMethods.MOD_ALT | NativeMethods.MOD_NOREPEAT, 0x50);

        // Win + Alt + S: 0x53 (VK_S = 83)
        NativeMethods.RegisterHotKey(_hWnd, HotkeyOpenSettingsId, NativeMethods.MOD_WIN | NativeMethods.MOD_ALT | NativeMethods.MOD_NOREPEAT, 0x53);

        _isRegistered = true;
    }

    public void HandleHotkeyMessage(int id)
    {
        switch (id)
        {
            case HotkeyToggleExpandId:
                ToggleExpandRequested?.Invoke();
                break;
            case HotkeyTogglePinId:
                TogglePinRequested?.Invoke();
                break;
            case HotkeyOpenSettingsId:
                OpenSettingsRequested?.Invoke();
                break;
        }
    }

    public void Dispose()
    {
        if (!_isRegistered || _hWnd == IntPtr.Zero) return;

        NativeMethods.UnregisterHotKey(_hWnd, HotkeyToggleExpandId);
        NativeMethods.UnregisterHotKey(_hWnd, HotkeyTogglePinId);
        NativeMethods.UnregisterHotKey(_hWnd, HotkeyOpenSettingsId);

        _isRegistered = false;
        _hWnd = IntPtr.Zero;
    }
}
