namespace Ledge.Core.Services;

using System;
using System.Threading;
using Microsoft.Win32;
using NAudio.CoreAudioApi;

public sealed record HardwareActivity(
    bool IsMicrophoneActive,
    bool IsCameraActive
);

public interface IHardwareAwarenessService : IDisposable
{
    HardwareActivity Current { get; }
    event Action<HardwareActivity>? ActivityChanged;
    void Refresh();
}

public sealed class HardwareAwarenessService : IHardwareAwarenessService
{
    private readonly Timer _pollTimer;
    private HardwareActivity _lastActivity = new(false, false);
    private bool _isDisposed;

    public HardwareActivity Current => _lastActivity;
    public event Action<HardwareActivity>? ActivityChanged;

    public HardwareAwarenessService(int pollIntervalMs = 2000)
    {
        _lastActivity = CheckHardwareActivity();
        _pollTimer = new Timer(OnPoll, null, pollIntervalMs, pollIntervalMs);
    }

    private void OnPoll(object? state)
    {
        if (_isDisposed) return;
        Refresh();
    }

    public void Refresh()
    {
        var newActivity = CheckHardwareActivity();
        if (newActivity != _lastActivity)
        {
            _lastActivity = newActivity;
            ActivityChanged?.Invoke(newActivity);
        }
    }

    private static HardwareActivity CheckHardwareActivity()
    {
        bool micActive = IsMicrophoneInUse();
        bool camActive = IsCameraInUse();
        return new HardwareActivity(micActive, camActive);
    }

    private static bool IsMicrophoneInUse()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            var captureDevices = enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active);
            foreach (var device in captureDevices)
            {
                try
                {
                    var sessionManager = device.AudioSessionManager;
                    if (sessionManager == null) continue;

                    var sessions = sessionManager.Sessions;
                    for (int i = 0; i < sessions.Count; i++)
                    {
                        var session = sessions[i];
                        if (session.State == NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateActive)
                        {
                            return true;
                        }
                    }
                }
                catch
                {
                }
            }
        }
        catch
        {
        }

        return false;
    }

    private static bool IsCameraInUse()
    {
        // Windows 10/11 Capability Access Manager Consent Store for webcam
        const string basePath = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\webcam";
        try
        {
            using var baseKey = Registry.CurrentUser.OpenSubKey(basePath);
            if (baseKey == null) return false;

            // Check packaged UWP apps
            foreach (var subKeyName in baseKey.GetSubKeyNames())
            {
                if (string.Equals(subKeyName, "NonPackaged", StringComparison.OrdinalIgnoreCase)) continue;
                using var appKey = baseKey.OpenSubKey(subKeyName);
                if (appKey != null && IsAppUsingCamera(appKey))
                {
                    return true;
                }
            }

            // Check NonPackaged win32 apps
            using var nonPackagedKey = baseKey.OpenSubKey("NonPackaged");
            if (nonPackagedKey != null)
            {
                foreach (var appSubKeyName in nonPackagedKey.GetSubKeyNames())
                {
                    using var appKey = nonPackagedKey.OpenSubKey(appSubKeyName);
                    if (appKey != null && IsAppUsingCamera(appKey))
                    {
                        return true;
                    }
                }
            }
        }
        catch
        {
        }

        return false;
    }

    private static bool IsAppUsingCamera(RegistryKey key)
    {
        try
        {
            var start = key.GetValue("LastUsedTimeStart") as long?;
            var stop = key.GetValue("LastUsedTimeStop") as long?;
            if (start.HasValue)
            {
                // If stop is 0 or start is after stop, webcam stream is currently active
                if (!stop.HasValue || stop.Value == 0 || start.Value > stop.Value)
                {
                    return true;
                }
            }
        }
        catch
        {
        }

        return false;
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;
        _pollTimer.Dispose();
    }
}
