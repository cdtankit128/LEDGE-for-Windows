namespace Ledge.Core.Services;

using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using Ledge.Core.Abstractions;

/// <summary>
/// Audio reactive service capturing system audio via WASAPI loopback and computing
/// real-time FFT spectrum, peak, RMS, and smoothed logarithmic frequency bands.
/// </summary>
public sealed class WasapiAudioReactiveService : IAudioReactiveService
{
    private readonly object _lifecycleLock = new();
    private readonly object _ringBufferLock = new();
    private readonly object _settingsLock = new();
    private readonly object _ballisticsLock = new();

    private readonly Func<IWaveIn>? _captureFactory;
    private IWaveIn? _capture;
    private AudioReactiveSettings _settings;
    private float[] _previousBands;
    private float _recentPeakTracker = 0.2f;
    private readonly float[] _ringBuffer;
    private int _ringBufferWritePos;
    private int _availableSamples;

    private bool _isCapturing;
    private bool _isDeviceAvailable;
    private bool _isDisposed;
    private CancellationTokenSource? _reconnectCts;
    private MMDeviceEnumerator? _deviceEnumerator;
    private AudioEndpointNotificationClient? _notificationClient;

    private int _sampleRate = 44100;
    private int _channels = 2;
    private int _bitsPerSample = 32;
    private WaveFormatEncoding _encoding = WaveFormatEncoding.IeeeFloat;

    public event EventHandler<AudioVisualizationFrame>? FrameRendered;
    public event Action<string, bool>? AudioEndpointChanged;

    public bool IsCapturing
    {
        get
        {
            lock (_lifecycleLock)
            {
                return _isCapturing;
            }
        }
    }

    public bool IsDeviceAvailable
    {
        get
        {
            lock (_lifecycleLock)
            {
                return _isDeviceAvailable;
            }
        }
    }

    public WasapiAudioReactiveService() : this(null, null) { }

    public WasapiAudioReactiveService(
        AudioReactiveSettings? settings = null,
        Func<IWaveIn>? captureFactory = null)
    {
        _settings = settings ?? new AudioReactiveSettings();
        _captureFactory = captureFactory;
        _previousBands = new float[_settings.BandCount];
        _ringBuffer = new float[Math.Max(_settings.FftSize * 2, 4096)];

        if (_captureFactory == null)
        {
            try
            {
                _deviceEnumerator = new MMDeviceEnumerator();
                _isDeviceAvailable = _deviceEnumerator.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                _notificationClient = new AudioEndpointNotificationClient(this);
                _deviceEnumerator.RegisterEndpointNotificationCallback(_notificationClient);
            }
            catch
            {
                _isDeviceAvailable = false;
            }
        }
    }

    public void Start()
    {
        lock (_lifecycleLock)
        {
            if (_isDisposed || _isCapturing) return;
            CancelReconnect();
            TryInitializeAndStartCapture();
        }
    }

    public void Stop()
    {
        lock (_lifecycleLock)
        {
            CancelReconnect();
            if (!_isCapturing && _capture == null) return;
            _isCapturing = false;

            CleanupCaptureInstance();
        }
    }

    public void UpdateSettings(AudioReactiveSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        lock (_settingsLock)
        {
            _settings = settings;
        }

        lock (_ballisticsLock)
        {
            if (_previousBands.Length != settings.BandCount)
            {
                _previousBands = new float[settings.BandCount];
            }
        }
    }

    private bool TryInitializeAndStartCapture()
    {
        try
        {
            if (_captureFactory != null)
            {
                _capture = _captureFactory();
                if (_capture == null)
                {
                    _isDeviceAvailable = false;
                    _isCapturing = false;
                    ScheduleReconnect();
                    return false;
                }
            }
            else
            {
                using var enumerator = new MMDeviceEnumerator();
                if (!enumerator.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia))
                {
                    _isDeviceAvailable = false;
                    _isCapturing = false;
                    ScheduleReconnect();
                    return false;
                }

                var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                _capture = new WasapiLoopbackCapture(device);
            }

            if (_capture.WaveFormat != null)
            {
                _sampleRate = _capture.WaveFormat.SampleRate;
                _channels = _capture.WaveFormat.Channels;
                _bitsPerSample = _capture.WaveFormat.BitsPerSample;
                _encoding = _capture.WaveFormat.Encoding;
            }

            _capture.DataAvailable += OnDataAvailable;
            _capture.RecordingStopped += OnRecordingStopped;
            _capture.StartRecording();

            if (_capture.WaveFormat != null)
            {
                _sampleRate = _capture.WaveFormat.SampleRate;
                _channels = _capture.WaveFormat.Channels;
                _bitsPerSample = _capture.WaveFormat.BitsPerSample;
                _encoding = _capture.WaveFormat.Encoding;
            }

            _isCapturing = true;
            _isDeviceAvailable = true;
            return true;
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            _isDeviceAvailable = false;
            _isCapturing = false;
            CleanupCaptureInstance();
            ScheduleReconnect();
            return false;
        }
        catch
        {
            _isDeviceAvailable = false;
            _isCapturing = false;
            CleanupCaptureInstance();
            ScheduleReconnect();
            return false;
        }
    }

    private void CleanupCaptureInstance()
    {
        if (_capture != null)
        {
            try
            {
                _capture.DataAvailable -= OnDataAvailable;
                _capture.RecordingStopped -= OnRecordingStopped;
                _capture.StopRecording();
                _capture.Dispose();
            }
            catch { }
            finally
            {
                _capture = null;
            }
        }
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (e.BytesRecorded <= 0) return;

        int channels = _channels > 0 ? _channels : 2;
        int bytesRecorded = e.BytesRecorded;
        byte[] buffer = e.Buffer;

        if (_bitsPerSample == 16)
        {
            ReadOnlySpan<short> shortSpan = MemoryMarshal.Cast<byte, short>(buffer.AsSpan(0, bytesRecorded));
            int frameCount = shortSpan.Length / channels;
            lock (_ringBufferLock)
            {
                for (int i = 0; i < frameCount; i++)
                {
                    float left = shortSpan[i * channels] / 32768.0f;
                    float right = channels >= 2 ? shortSpan[i * channels + 1] / 32768.0f : left;
                    PushSampleToRingBuffer((left + right) * 0.5f);
                }
            }
        }
        else if (_bitsPerSample == 24)
        {
            int bytesPerFrame = channels * 3;
            int frameCount = bytesRecorded / bytesPerFrame;
            lock (_ringBufferLock)
            {
                for (int i = 0; i < frameCount; i++)
                {
                    int baseIdx = i * bytesPerFrame;
                    int leftInt = (sbyte)buffer[baseIdx + 2] << 16 | buffer[baseIdx + 1] << 8 | buffer[baseIdx];
                    float left = leftInt / 8388608.0f;
                    float right = left;
                    if (channels >= 2 && baseIdx + 5 < bytesRecorded)
                    {
                        int rIdx = baseIdx + 3;
                        int rightInt = (sbyte)buffer[rIdx + 2] << 16 | buffer[rIdx + 1] << 8 | buffer[rIdx];
                        right = rightInt / 8388608.0f;
                    }
                    PushSampleToRingBuffer((left + right) * 0.5f);
                }
            }
        }
        else
        {
            // 32-bit float (default WASAPI mix format)
            ReadOnlySpan<float> floatSpan = MemoryMarshal.Cast<byte, float>(buffer.AsSpan(0, bytesRecorded));
            int frameCount = floatSpan.Length / channels;
            lock (_ringBufferLock)
            {
                for (int i = 0; i < frameCount; i++)
                {
                    float mono = channels >= 2
                        ? (floatSpan[i * channels] + floatSpan[i * channels + 1]) * 0.5f
                        : floatSpan[i * channels];
                    PushSampleToRingBuffer(mono);
                }
            }
        }

        AudioReactiveSettings settings;
        lock (_settingsLock)
        {
            settings = _settings;
        }

        int fftSize = settings.FftSize;
        float[] snapshot = new float[fftSize];
        lock (_ringBufferLock)
        {
            int count = Math.Min(_availableSamples, fftSize);
            int startOffset = fftSize - count;
            for (int i = 0; i < count; i++)
            {
                int readPos = (_ringBufferWritePos - count + i + _ringBuffer.Length) % _ringBuffer.Length;
                snapshot[startOffset + i] = _ringBuffer[readPos];
            }
        }

        float peak = AudioDspEngine.ComputePeakVolume(snapshot);
        float rms = AudioDspEngine.ComputeRmsVolume(snapshot);
        float adaptiveGain = AudioDspEngine.ComputeAdaptiveGain(peak, rms, ref _recentPeakTracker);
        float[] fftMagnitudes = AudioDspEngine.ComputeFftMagnitudes(snapshot, fftSize);
        float[] rawBands = AudioDspEngine.GroupIntoLogarithmicBands(
            fftMagnitudes,
            settings.BandCount,
            sampleRate: _sampleRate,
            sensitivity: settings.Sensitivity * adaptiveGain);

        float[] smoothedBands;
        lock (_ballisticsLock)
        {
            if (_previousBands.Length != settings.BandCount)
            {
                _previousBands = new float[settings.BandCount];
            }

            smoothedBands = AudioDspEngine.ApplyBallistics(
                rawBands,
                _previousBands,
                settings.AttackFactor,
                settings.DecayFactor);
            _previousBands = smoothedBands;
        }

        bool isSilent = peak < 0.001f && rms < 0.001f;
        var frame = new AudioVisualizationFrame
        {
            PeakAmplitude = peak,
            RmsVolume = rms,
            SpectrumBands = smoothedBands,
            IsSilent = isSilent
        };

        FrameRendered?.Invoke(this, frame);
    }

    private void PushSampleToRingBuffer(float mono)
    {
        _ringBuffer[_ringBufferWritePos] = mono;
        _ringBufferWritePos = (_ringBufferWritePos + 1) % _ringBuffer.Length;
        if (_availableSamples < _ringBuffer.Length)
        {
            _availableSamples++;
        }
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        lock (_lifecycleLock)
        {
            _isCapturing = false;
            _isDeviceAvailable = false;
            CleanupCaptureInstance();

            if (!_isDisposed)
            {
                ScheduleReconnect();
            }
        }

        int bandCount;
        lock (_settingsLock)
        {
            bandCount = _settings.BandCount;
        }

        FrameRendered?.Invoke(this, AudioVisualizationFrame.Empty(bandCount));
    }

    private void ScheduleReconnect()
    {
        CancelReconnect();
        if (_isDisposed) return;

        _reconnectCts = new CancellationTokenSource();
        var token = _reconnectCts.Token;

        Task.Run(async () =>
        {
            while (!token.IsCancellationRequested && !_isDisposed)
            {
                try
                {
                    await Task.Delay(800, token);
                    if (token.IsCancellationRequested || _isDisposed) break;

                    lock (_lifecycleLock)
                    {
                        if (!_isDisposed)
                        {
                            CleanupCaptureInstance();
                            _isCapturing = false;
                            if (TryInitializeAndStartCapture())
                            {
                                break;
                            }
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    // Continue retry loop
                }
            }
        }, token);
    }

    private void CancelReconnect()
    {
        try
        {
            _reconnectCts?.Cancel();
            _reconnectCts?.Dispose();
        }
        catch { }
        finally
        {
            _reconnectCts = null;
        }
    }

    public void Dispose()
    {
        lock (_lifecycleLock)
        {
            if (_isDisposed) return;
            _isDisposed = true;
            Stop();

            if (_deviceEnumerator != null && _notificationClient != null)
            {
                try { _deviceEnumerator.UnregisterEndpointNotificationCallback(_notificationClient); } catch { }
                _deviceEnumerator.Dispose();
                _deviceEnumerator = null;
                _notificationClient = null;
            }
        }
    }

    private void OnAudioDeviceChanged()
    {
        lock (_lifecycleLock)
        {
            if (_isDisposed) return;
            CancelReconnect();
            _isCapturing = false;
            CleanupCaptureInstance();

            if (!TryInitializeAndStartCapture())
            {
                ScheduleReconnect();
            }

            try
            {
                if (_deviceEnumerator != null)
                {
                    using var endpoint = _deviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                    if (endpoint != null)
                    {
                        string name = endpoint.FriendlyName;
                        bool isHeadphones = name.Contains("headphone", StringComparison.OrdinalIgnoreCase) ||
                                            name.Contains("airpod", StringComparison.OrdinalIgnoreCase) ||
                                            name.Contains("bud", StringComparison.OrdinalIgnoreCase) ||
                                            name.Contains("ear", StringComparison.OrdinalIgnoreCase);
                        AudioEndpointChanged?.Invoke(name, isHeadphones);
                    }
                }
            }
            catch
            {
            }
        }
    }

    private sealed class AudioEndpointNotificationClient : NAudio.CoreAudioApi.Interfaces.IMMNotificationClient
    {
        private readonly WasapiAudioReactiveService _service;
        public AudioEndpointNotificationClient(WasapiAudioReactiveService service) => _service = service;

        public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
        {
            if (flow == DataFlow.Render)
            {
                _service.OnAudioDeviceChanged();
            }
        }

        public void OnDeviceStateChanged(string deviceId, DeviceState newState)
        {
            _service.OnAudioDeviceChanged();
        }

        public void OnDeviceAdded(string pwstrDeviceId)
        {
            _service.OnAudioDeviceChanged();
        }

        public void OnDeviceRemoved(string pwstrDeviceId)
        {
            _service.OnAudioDeviceChanged();
        }

        public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }
    }
}
