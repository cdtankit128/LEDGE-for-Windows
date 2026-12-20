namespace Ledge.Tests.Mocks;

using System;
using NAudio.Wave;

public sealed class MockWaveIn : IWaveIn
{
    public WaveFormat WaveFormat { get; set; } = WaveFormat.CreateIeeeFloatWaveFormat(44100, 2);

    public int StartRecordingCalls { get; private set; }
    public int StopRecordingCalls { get; private set; }
    public bool IsRecording { get; private set; }
    public bool IsDisposed { get; private set; }

    public event EventHandler<WaveInEventArgs>? DataAvailable;
    public event EventHandler<StoppedEventArgs>? RecordingStopped;

    public void StartRecording()
    {
        StartRecordingCalls++;
        IsRecording = true;
    }

    public void StopRecording()
    {
        StopRecordingCalls++;
        IsRecording = false;
        RecordingStopped?.Invoke(this, new StoppedEventArgs());
    }

    public void SimulateDataAvailable(byte[] buffer, int bytesRecorded)
    {
        DataAvailable?.Invoke(this, new WaveInEventArgs(buffer, bytesRecorded));
    }

    public void SimulateDeviceDisconnect(Exception? ex = null)
    {
        IsRecording = false;
        RecordingStopped?.Invoke(this, new StoppedEventArgs(ex ?? new System.Runtime.InteropServices.COMException("Device invalidated", -2004287484)));
    }

    public void Dispose()
    {
        IsDisposed = true;
    }
}
