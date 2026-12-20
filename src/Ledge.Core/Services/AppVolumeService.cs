namespace Ledge.Core.Services;

using System;
using System.Diagnostics;
using NAudio.CoreAudioApi;

public interface IAppVolumeService : IDisposable
{
    string ActiveAppName { get; }
    float Volume { get; }
    int VolumePercent { get; }
    bool IsMuted { get; }
    bool HasActiveApp { get; }

    event EventHandler? VolumeChanged;

    void SetVolume(float volume);
    void ChangeVolume(float delta);
    void ToggleMute();
    void Refresh(string? preferredAppName = null);
}

public sealed class AppVolumeService : IAppVolumeService
{
    private readonly object _lock = new();
    private MMDeviceEnumerator? _enumerator;
    private string _activeAppName = "Audio";
    private int _activeProcessId = 0;
    private float _volume = 1.0f;
    private bool _isMuted = false;
    private bool _hasActiveApp = false;

    public string ActiveAppName => _activeAppName;
    public float Volume => _volume;
    public int VolumePercent => (int)Math.Round(_volume * 100f);
    public bool IsMuted => _isMuted;
    public bool HasActiveApp => _hasActiveApp;

    public event EventHandler? VolumeChanged;

    public AppVolumeService()
    {
        try
        {
            _enumerator = new MMDeviceEnumerator();
        }
        catch { }

        Refresh();
    }

    public void Refresh(string? preferredAppName = null)
    {
        lock (_lock)
        {
            try
            {
                if (_enumerator == null) return;

                using var device = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                if (device == null) return;

                var sessionManager = device.AudioSessionManager;
                if (sessionManager == null) return;

                var sessions = sessionManager.Sessions;
                if (sessions == null || sessions.Count == 0) return;

                AudioSessionControl? selectedSession = null;
                string selectedName = "Audio";
                int selectedPid = 0;

                // Priority 1: Match preferred app name (e.g. from SMTC media source)
                if (!string.IsNullOrWhiteSpace(preferredAppName))
                {
                    string prefLower = preferredAppName.ToLowerInvariant();
                    for (int i = 0; i < sessions.Count; i++)
                    {
                        var s = sessions[i];
                        int pid = (int)s.GetProcessID;
                        if (pid <= 0) continue;

                        string pName = GetProcessName(pid);
                        if (pName.ToLowerInvariant().Contains(prefLower) || prefLower.Contains(pName.ToLowerInvariant()))
                        {
                            selectedSession = s;
                            selectedName = FormatFriendlyName(pName);
                            selectedPid = pid;
                            break;
                        }
                    }
                }

                // Priority 2: Find active browser or media player
                if (selectedSession == null)
                {
                    string[] targetApps = { "brave", "chrome", "msedge", "firefox", "spotify", "vlc", "foobar2000", "musicbee", "wmplayer" };
                    for (int i = 0; i < sessions.Count; i++)
                    {
                        var s = sessions[i];
                        int pid = (int)s.GetProcessID;
                        if (pid <= 0) continue;

                        string pName = GetProcessName(pid).ToLowerInvariant();
                        foreach (var target in targetApps)
                        {
                            if (pName.Contains(target))
                            {
                                selectedSession = s;
                                selectedName = FormatFriendlyName(pName);
                                selectedPid = pid;
                                break;
                            }
                        }

                        if (selectedSession != null) break;
                    }
                }

                // Priority 3: First active non-system session
                if (selectedSession == null)
                {
                    for (int i = 0; i < sessions.Count; i++)
                    {
                        var s = sessions[i];
                        int pid = (int)s.GetProcessID;
                        if (pid <= 0) continue;

                        string pName = GetProcessName(pid);
                        if (!string.Equals(pName, "idle", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(pName, "system", StringComparison.OrdinalIgnoreCase))
                        {
                            selectedSession = s;
                            selectedName = FormatFriendlyName(pName);
                            selectedPid = pid;
                            break;
                        }
                    }
                }

                if (selectedSession != null)
                {
                    _activeAppName = selectedName;
                    _activeProcessId = selectedPid;
                    _volume = Math.Clamp(selectedSession.SimpleAudioVolume.Volume, 0f, 1f);
                    _isMuted = selectedSession.SimpleAudioVolume.Mute;
                    _hasActiveApp = true;
                }
                else
                {
                    _hasActiveApp = false;
                }
            }
            catch
            {
                // Ignore COM errors during audio device transition
            }
        }

        VolumeChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetVolume(float volume)
    {
        lock (_lock)
        {
            float clamped = Math.Clamp(volume, 0f, 1f);
            _volume = clamped;

            ApplyToActiveSessions(s => s.SimpleAudioVolume.Volume = clamped);
        }

        VolumeChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ChangeVolume(float delta)
    {
        SetVolume(_volume + delta);
    }

    public void ToggleMute()
    {
        lock (_lock)
        {
            _isMuted = !_isMuted;
            ApplyToActiveSessions(s => s.SimpleAudioVolume.Mute = _isMuted);
        }

        VolumeChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ApplyToActiveSessions(Action<AudioSessionControl> action)
    {
        try
        {
            if (_enumerator == null || _activeProcessId <= 0) return;

            using var device = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            if (device?.AudioSessionManager?.Sessions == null) return;

            var sessions = device.AudioSessionManager.Sessions;
            for (int i = 0; i < sessions.Count; i++)
            {
                var s = sessions[i];
                if ((int)s.GetProcessID == _activeProcessId)
                {
                    action(s);
                }
            }
        }
        catch { }
    }

    private static string GetProcessName(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            return p.ProcessName;
        }
        catch
        {
            return "Audio";
        }
    }

    private static string FormatFriendlyName(string procName)
    {
        string lower = procName.ToLowerInvariant();
        if (lower.Contains("brave")) return "Brave";
        if (lower.Contains("chrome")) return "Chrome";
        if (lower.Contains("msedge") || lower.Contains("edge")) return "Edge";
        if (lower.Contains("firefox")) return "Firefox";
        if (lower.Contains("spotify")) return "Spotify";
        if (lower.Contains("vlc")) return "VLC";
        if (lower.Contains("wmplayer")) return "Windows Media Player";

        return char.ToUpper(procName[0]) + procName.Substring(1);
    }

    public void Dispose()
    {
        _enumerator?.Dispose();
        _enumerator = null;
    }
}
