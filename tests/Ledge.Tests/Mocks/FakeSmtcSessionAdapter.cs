namespace Ledge.Tests.Mocks;

using System;
using System.Threading.Tasks;
using Ledge.Core.Abstractions;

public sealed class FakeSmtcSession : ISmtcSessionAdapter
{
    public string SourceAppUserModelId { get; set; } = "Spotify.exe";

    public SmtcMediaPropertiesSnapshot? Properties { get; set; } = new()
    {
        Title = "Blinding Lights",
        Artist = "The Weeknd",
        AlbumTitle = "After Hours"
    };

    public SmtcPlaybackInfoSnapshot PlaybackInfo { get; set; } = new()
    {
        Status = MediaPlaybackStatus.Playing,
        CanPlay = true,
        CanPause = true,
        CanSkipNext = true,
        CanSkipPrevious = true
    };

    public int PlayCalls { get; private set; }
    public int PauseCalls { get; private set; }
    public int ToggleCalls { get; private set; }
    public int SkipNextCalls { get; private set; }
    public int SkipPreviousCalls { get; private set; }

    public bool PlayResult { get; set; } = true;
    public bool PauseResult { get; set; } = true;
    public bool ToggleResult { get; set; } = true;
    public bool SkipNextResult { get; set; } = true;
    public bool SkipPreviousResult { get; set; } = true;

    public bool ShouldThrowOnCommand { get; set; }
    public bool ShouldThrowOnGetProperties { get; set; }
    public int GetPropertiesDelayMs { get; set; }

    public bool IsDisposed { get; private set; }

    public event EventHandler? MediaPropertiesChanged;
    public event EventHandler? PlaybackInfoChanged;
    public event EventHandler? TimelinePropertiesChanged;

    public void TriggerMediaPropertiesChanged() => MediaPropertiesChanged?.Invoke(this, EventArgs.Empty);
    public void TriggerPlaybackInfoChanged() => PlaybackInfoChanged?.Invoke(this, EventArgs.Empty);
    public void TriggerTimelinePropertiesChanged() => TimelinePropertiesChanged?.Invoke(this, EventArgs.Empty);

    public SmtcTimelinePropertiesSnapshot TimelineProperties { get; set; } = new()
    {
        StartTime = TimeSpan.Zero,
        EndTime = TimeSpan.FromMinutes(3.5),
        Position = TimeSpan.FromMinutes(1.0)
    };

    public SmtcTimelinePropertiesSnapshot GetTimelineProperties() => TimelineProperties;

    public Task<bool> TryChangePlaybackPositionAsync(long positionTicks) => Task.FromResult(true);

    public async Task<SmtcMediaPropertiesSnapshot?> GetMediaPropertiesAsync()
    {
        if (ShouldThrowOnGetProperties)
            throw new InvalidOperationException("Failed to read media properties from session.");

        if (GetPropertiesDelayMs > 0)
            await Task.Delay(GetPropertiesDelayMs);

        return Properties;
    }

    public SmtcPlaybackInfoSnapshot GetPlaybackInfo() => PlaybackInfo;

    public Task<bool> TryPlayAsync()
    {
        PlayCalls++;
        if (ShouldThrowOnCommand)
            throw new InvalidOperationException("Playback RPC command failed.");

        if (PlayResult)
        {
            PlaybackInfo = PlaybackInfo with { Status = MediaPlaybackStatus.Playing };
            TriggerPlaybackInfoChanged();
        }

        return Task.FromResult(PlayResult);
    }

    public Task<bool> TryPauseAsync()
    {
        PauseCalls++;
        if (ShouldThrowOnCommand)
            throw new InvalidOperationException("Pause RPC command failed.");

        if (PauseResult)
        {
            PlaybackInfo = PlaybackInfo with { Status = MediaPlaybackStatus.Paused };
            TriggerPlaybackInfoChanged();
        }

        return Task.FromResult(PauseResult);
    }

    public Task<bool> TryTogglePlayPauseAsync()
    {
        ToggleCalls++;
        if (ShouldThrowOnCommand)
            throw new InvalidOperationException("Toggle RPC command failed.");

        return Task.FromResult(ToggleResult);
    }

    public Task<bool> TrySkipNextAsync()
    {
        SkipNextCalls++;
        if (ShouldThrowOnCommand)
            throw new InvalidOperationException("SkipNext RPC command failed.");

        return Task.FromResult(SkipNextResult);
    }

    public Task<bool> TrySkipPreviousAsync()
    {
        SkipPreviousCalls++;
        if (ShouldThrowOnCommand)
            throw new InvalidOperationException("SkipPrevious RPC command failed.");

        return Task.FromResult(SkipPreviousResult);
    }

    public void Dispose()
    {
        IsDisposed = true;
    }
}

public sealed class FakeSmtcSessionManager : ISmtcSessionManagerAdapter
{
    public bool IsAvailable { get; set; } = true;
    public ISmtcSessionAdapter? CurrentSession { get; set; }
    public bool IsDisposed { get; private set; }

    public event EventHandler? CurrentSessionChanged;

    public void TriggerCurrentSessionChanged(ISmtcSessionAdapter? newSession)
    {
        CurrentSession = newSession;
        CurrentSessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void TriggerCurrentSessionChanged()
    {
        CurrentSessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public ISmtcSessionAdapter? GetCurrentSession() => CurrentSession;
    public System.Collections.Generic.List<ISmtcSessionAdapter> Sessions { get; set; } = new();
    public System.Collections.Generic.IReadOnlyList<ISmtcSessionAdapter> GetSessions() => Sessions;

    public void Dispose()
    {
        IsDisposed = true;
    }
}
