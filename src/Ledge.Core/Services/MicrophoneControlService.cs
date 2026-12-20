namespace Ledge.Core.Services;

using System;
using NAudio.CoreAudioApi;

public interface IMicrophoneControlService : IDisposable
{
    bool IsMuted { get; }
    event Action<bool>? MuteStateChanged;
    void ToggleMute();
    void SetMute(bool mute);
    void Refresh();
}

public sealed class MicrophoneControlService : IMicrophoneControlService
{
    private bool _isMuted;
    private bool _isDisposed;

    public bool IsMuted => _isMuted;
    public event Action<bool>? MuteStateChanged;

    public MicrophoneControlService()
    {
        Refresh();
    }

    public void Refresh()
    {
        if (_isDisposed) return;
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var mic = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
            if (mic != null)
            {
                bool muted = mic.AudioEndpointVolume.Mute;
                if (muted != _isMuted)
                {
                    _isMuted = muted;
                    MuteStateChanged?.Invoke(_isMuted);
                }
            }
        }
        catch
        {
        }
    }

    public void ToggleMute()
    {
        SetMute(!_isMuted);
    }

    public void SetMute(bool mute)
    {
        _isMuted = mute;
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var mic = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
            if (mic != null)
            {
                mic.AudioEndpointVolume.Mute = mute;
            }
        }
        catch
        {
        }

        MuteStateChanged?.Invoke(_isMuted);
    }

    public void Dispose()
    {
        _isDisposed = true;
    }
}
