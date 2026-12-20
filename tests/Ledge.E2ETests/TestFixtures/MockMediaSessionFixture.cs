using Ledge.Core.Abstractions;

namespace Ledge.E2ETests.TestFixtures;

public sealed class MockMediaSessionFixture : IMediaService
{
    public MediaTrackInfo CurrentTrack { get; private set; } = MediaTrackInfo.Empty;
    public bool IsAvailable { get; set; } = true;

    public int PlayCalls { get; private set; }
    public int PauseCalls { get; private set; }
    public int TogglePlayPauseCalls { get; private set; }
    public int SkipNextCalls { get; private set; }
    public int SkipPreviousCalls { get; private set; }
    public int RefreshCalls { get; private set; }

    public event EventHandler<MediaTrackInfo>? TrackInfoChanged;

    public void UpdateTrack(MediaTrackInfo track)
    {
        CurrentTrack = track;
        TrackInfoChanged?.Invoke(this, CurrentTrack);
    }

    public void SetPlaybackStatus(MediaPlaybackStatus status)
    {
        CurrentTrack = CurrentTrack with { Status = status };
        TrackInfoChanged?.Invoke(this, CurrentTrack);
    }

    public void SimulateSessionTerminated()
    {
        CurrentTrack = CurrentTrack with
        {
            Status = MediaPlaybackStatus.Stopped,
            IsActiveSession = false,
            CanPlay = false,
            CanPause = false,
            CanSkipNext = false,
            CanSkipPrevious = false
        };
        TrackInfoChanged?.Invoke(this, CurrentTrack);
    }

    public Task<bool> PlayAsync()
    {
        PlayCalls++;
        if (!IsAvailable || !CurrentTrack.IsActiveSession || !CurrentTrack.CanPlay)
            return Task.FromResult(false);

        SetPlaybackStatus(MediaPlaybackStatus.Playing);
        return Task.FromResult(true);
    }

    public Task<bool> PauseAsync()
    {
        PauseCalls++;
        if (!IsAvailable || !CurrentTrack.IsActiveSession || !CurrentTrack.CanPause)
            return Task.FromResult(false);

        SetPlaybackStatus(MediaPlaybackStatus.Paused);
        return Task.FromResult(true);
    }

    public Task<bool> TogglePlayPauseAsync()
    {
        TogglePlayPauseCalls++;
        if (!IsAvailable || !CurrentTrack.IsActiveSession)
            return Task.FromResult(false);

        if (CurrentTrack.Status == MediaPlaybackStatus.Playing)
        {
            return PauseAsync();
        }
        else
        {
            return PlayAsync();
        }
    }

    public Task<bool> SkipNextAsync()
    {
        SkipNextCalls++;
        if (!IsAvailable || !CurrentTrack.IsActiveSession || !CurrentTrack.CanSkipNext)
            return Task.FromResult(false);

        return Task.FromResult(true);
    }

    public Task<bool> SkipPreviousAsync()
    {
        SkipPreviousCalls++;
        if (!IsAvailable || !CurrentTrack.IsActiveSession || !CurrentTrack.CanSkipPrevious)
            return Task.FromResult(false);

        return Task.FromResult(true);
    }

    public int TrySeekCalls { get; private set; }

    public Task<bool> TrySeekAsync(TimeSpan position)
    {
        TrySeekCalls++;
        if (!IsAvailable || !CurrentTrack.IsActiveSession)
            return Task.FromResult(false);

        CurrentTrack = CurrentTrack with { Position = position };
        TrackInfoChanged?.Invoke(this, CurrentTrack);
        return Task.FromResult(true);
    }

    public Task RefreshAsync()
    {
        RefreshCalls++;
        TrackInfoChanged?.Invoke(this, CurrentTrack);
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        TrackInfoChanged = null;
    }
}
