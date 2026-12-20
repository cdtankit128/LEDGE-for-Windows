namespace Ledge.Core.Abstractions;

using Ledge.Core.Models;

public interface IAudioReactiveService : IDisposable
{
    event EventHandler<AudioVisualizationFrame>? FrameRendered;
    event Action<string, bool>? AudioEndpointChanged;
    bool IsCapturing { get; }
    bool IsDeviceAvailable { get; }
    void Start();
    void Stop();
    void UpdateSettings(AudioReactiveSettings settings);
}
