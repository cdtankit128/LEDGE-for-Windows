namespace Ledge.Core.Abstractions;

using Ledge.Core.Models;

public interface IMediaService : IDisposable
{
    event EventHandler<MediaTrackInfo>? TrackInfoChanged;
    MediaTrackInfo CurrentTrack { get; }
    bool IsAvailable { get; }
    Task<bool> PlayAsync();
    Task<bool> PauseAsync();
    Task<bool> TogglePlayPauseAsync();
    Task<bool> SkipNextAsync();
    Task<bool> SkipPreviousAsync();
    Task<bool> TrySeekAsync(TimeSpan position);
    Task RefreshAsync();
}
