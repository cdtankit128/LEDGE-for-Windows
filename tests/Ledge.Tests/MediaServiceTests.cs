namespace Ledge.Tests;

using System;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using Ledge.Core.Abstractions;
using Ledge.Core.Services;
using Ledge.Tests.Mocks;

public class MediaServiceTests
{
    [Fact]
    public void Constructor_WithNullSession_InitializesToIdleState()
    {
        var manager = new FakeSmtcSessionManager { CurrentSession = null };
        using var service = new WinRtMediaService(manager);

        Assert.True(service.IsAvailable);
        Assert.NotNull(service.CurrentTrack);
        Assert.Equal(string.Empty, service.CurrentTrack.Title);
        Assert.Equal(string.Empty, service.CurrentTrack.Artist);
        Assert.Equal(string.Empty, service.CurrentTrack.AlbumTitle);
        Assert.Null(service.CurrentTrack.ThumbnailBytes);
        Assert.Equal(MediaPlaybackStatus.Stopped, service.CurrentTrack.Status);
        Assert.False(service.CurrentTrack.IsActiveSession);
        Assert.Equal("No Media Playing", service.CurrentTrack.DisplayTitle);
        Assert.Equal("Unknown Artist", service.CurrentTrack.DisplayArtist);
    }

    [Fact]
    public async Task Constructor_WithActiveSession_LoadsMetadataImmediately()
    {
        var session = new FakeSmtcSession
        {
            Properties = new SmtcMediaPropertiesSnapshot
            {
                Title = "Save Your Tears",
                Artist = "The Weeknd",
                AlbumTitle = "After Hours",
                ThumbnailBytes = new byte[] { 1, 2, 3, 4 }
            },
            PlaybackInfo = new SmtcPlaybackInfoSnapshot
            {
                Status = MediaPlaybackStatus.Playing,
                CanPlay = true,
                CanPause = true,
                CanSkipNext = true,
                CanSkipPrevious = true
            }
        };

        var manager = new FakeSmtcSessionManager { CurrentSession = session };
        using var service = new WinRtMediaService(manager);

        await service.RefreshAsync();

        Assert.Equal("Save Your Tears", service.CurrentTrack.Title);
        Assert.Equal("The Weeknd", service.CurrentTrack.Artist);
        Assert.Equal("After Hours", service.CurrentTrack.AlbumTitle);
        Assert.NotNull(service.CurrentTrack.ThumbnailBytes);
        Assert.Equal(4, service.CurrentTrack.ThumbnailBytes!.Length);
        Assert.Equal(MediaPlaybackStatus.Playing, service.CurrentTrack.Status);
        Assert.True(service.CurrentTrack.IsActiveSession);
        Assert.True(service.CurrentTrack.CanPlay);
        Assert.True(service.CurrentTrack.CanPause);
        Assert.True(service.CurrentTrack.CanSkipNext);
        Assert.True(service.CurrentTrack.CanSkipPrevious);
    }

    [Fact]
    public async Task IdleState_TransportCommands_ReturnFalseWithoutThrowing()
    {
        var manager = new FakeSmtcSessionManager { CurrentSession = null };
        using var service = new WinRtMediaService(manager);

        Assert.False(await service.PlayAsync());
        Assert.False(await service.PauseAsync());
        Assert.False(await service.TogglePlayPauseAsync());
        Assert.False(await service.SkipNextAsync());
        Assert.False(await service.SkipPreviousAsync());
    }

    [Fact]
    public async Task PlayAsync_WhenCanPlayIsTrue_CallsSessionAndUpdatesPlaybackStatus()
    {
        var session = new FakeSmtcSession
        {
            PlaybackInfo = new SmtcPlaybackInfoSnapshot
            {
                Status = MediaPlaybackStatus.Paused,
                CanPlay = true,
                CanPause = true
            }
        };

        var manager = new FakeSmtcSessionManager { CurrentSession = session };
        using var service = new WinRtMediaService(manager);
        await service.RefreshAsync();

        bool result = await service.PlayAsync();

        Assert.True(result);
        Assert.Equal(1, session.PlayCalls);
        Assert.Equal(MediaPlaybackStatus.Playing, service.CurrentTrack.Status);
    }

    [Fact]
    public async Task PlayAsync_WhenCanPlayIsFalse_ReturnsFalseWithoutCallingSession()
    {
        var session = new FakeSmtcSession
        {
            PlaybackInfo = new SmtcPlaybackInfoSnapshot
            {
                Status = MediaPlaybackStatus.Paused,
                CanPlay = false
            }
        };

        var manager = new FakeSmtcSessionManager { CurrentSession = session };
        using var service = new WinRtMediaService(manager);
        await service.RefreshAsync();

        bool result = await service.PlayAsync();

        Assert.False(result);
        Assert.Equal(0, session.PlayCalls);
    }

    [Fact]
    public async Task PauseAsync_WhenCanPauseIsTrue_CallsSessionAndUpdatesPlaybackStatus()
    {
        var session = new FakeSmtcSession
        {
            PlaybackInfo = new SmtcPlaybackInfoSnapshot
            {
                Status = MediaPlaybackStatus.Playing,
                CanPlay = true,
                CanPause = true
            }
        };

        var manager = new FakeSmtcSessionManager { CurrentSession = session };
        using var service = new WinRtMediaService(manager);
        await service.RefreshAsync();

        bool result = await service.PauseAsync();

        Assert.True(result);
        Assert.Equal(1, session.PauseCalls);
        Assert.Equal(MediaPlaybackStatus.Paused, service.CurrentTrack.Status);
    }

    [Fact]
    public async Task PauseAsync_WhenCanPauseIsFalse_ReturnsFalseWithoutCallingSession()
    {
        var session = new FakeSmtcSession
        {
            PlaybackInfo = new SmtcPlaybackInfoSnapshot
            {
                Status = MediaPlaybackStatus.Playing,
                CanPause = false
            }
        };

        var manager = new FakeSmtcSessionManager { CurrentSession = session };
        using var service = new WinRtMediaService(manager);
        await service.RefreshAsync();

        bool result = await service.PauseAsync();

        Assert.False(result);
        Assert.Equal(0, session.PauseCalls);
    }

    [Fact]
    public async Task SkipNextAsync_WhenCanSkipNextIsTrue_DispatchesSuccessfully()
    {
        var session = new FakeSmtcSession
        {
            PlaybackInfo = new SmtcPlaybackInfoSnapshot { CanSkipNext = true }
        };

        var manager = new FakeSmtcSessionManager { CurrentSession = session };
        using var service = new WinRtMediaService(manager);
        await service.RefreshAsync();

        bool result = await service.SkipNextAsync();

        Assert.True(result);
        Assert.Equal(1, session.SkipNextCalls);
    }

    [Fact]
    public async Task SkipNextAsync_WhenCanSkipNextIsFalse_ReturnsFalseWithoutCallingSession()
    {
        var session = new FakeSmtcSession
        {
            PlaybackInfo = new SmtcPlaybackInfoSnapshot { CanSkipNext = false }
        };

        var manager = new FakeSmtcSessionManager { CurrentSession = session };
        using var service = new WinRtMediaService(manager);
        await service.RefreshAsync();

        bool result = await service.SkipNextAsync();

        Assert.False(result);
        Assert.Equal(0, session.SkipNextCalls);
    }

    [Fact]
    public async Task SkipPreviousAsync_WhenCanSkipPreviousIsTrue_DispatchesSuccessfully()
    {
        var session = new FakeSmtcSession
        {
            PlaybackInfo = new SmtcPlaybackInfoSnapshot { CanSkipPrevious = true }
        };

        var manager = new FakeSmtcSessionManager { CurrentSession = session };
        using var service = new WinRtMediaService(manager);
        await service.RefreshAsync();

        bool result = await service.SkipPreviousAsync();

        Assert.True(result);
        Assert.Equal(1, session.SkipPreviousCalls);
    }

    [Fact]
    public async Task SkipPreviousAsync_WhenCanSkipPreviousIsFalse_ReturnsFalseWithoutCallingSession()
    {
        var session = new FakeSmtcSession
        {
            PlaybackInfo = new SmtcPlaybackInfoSnapshot { CanSkipPrevious = false }
        };

        var manager = new FakeSmtcSessionManager { CurrentSession = session };
        using var service = new WinRtMediaService(manager);
        await service.RefreshAsync();

        bool result = await service.SkipPreviousAsync();

        Assert.False(result);
        Assert.Equal(0, session.SkipPreviousCalls);
    }

    [Fact]
    public async Task TogglePlayPauseAsync_WhenPlaying_InvokesPause()
    {
        var session = new FakeSmtcSession
        {
            PlaybackInfo = new SmtcPlaybackInfoSnapshot
            {
                Status = MediaPlaybackStatus.Playing,
                CanPlay = true,
                CanPause = true
            }
        };

        var manager = new FakeSmtcSessionManager { CurrentSession = session };
        using var service = new WinRtMediaService(manager);
        await service.RefreshAsync();

        bool result = await service.TogglePlayPauseAsync();

        Assert.True(result);
        Assert.Equal(1, session.PauseCalls);
        Assert.Equal(0, session.PlayCalls);
        Assert.Equal(MediaPlaybackStatus.Paused, service.CurrentTrack.Status);
    }

    [Fact]
    public async Task TogglePlayPauseAsync_WhenPaused_InvokesPlay()
    {
        var session = new FakeSmtcSession
        {
            PlaybackInfo = new SmtcPlaybackInfoSnapshot
            {
                Status = MediaPlaybackStatus.Paused,
                CanPlay = true,
                CanPause = true
            }
        };

        var manager = new FakeSmtcSessionManager { CurrentSession = session };
        using var service = new WinRtMediaService(manager);
        await service.RefreshAsync();

        bool result = await service.TogglePlayPauseAsync();

        Assert.True(result);
        Assert.Equal(1, session.PlayCalls);
        Assert.Equal(0, session.PauseCalls);
        Assert.Equal(MediaPlaybackStatus.Playing, service.CurrentTrack.Status);
    }

    [Fact]
    public async Task RapidConsecutivePlayPause_ExecutesWithoutDeadlock()
    {
        var session = new FakeSmtcSession
        {
            PlaybackInfo = new SmtcPlaybackInfoSnapshot
            {
                Status = MediaPlaybackStatus.Paused,
                CanPlay = true,
                CanPause = true
            }
        };

        var manager = new FakeSmtcSessionManager { CurrentSession = session };
        using var service = new WinRtMediaService(manager);
        await service.RefreshAsync();

        for (int i = 0; i < 20; i++)
        {
            bool toggled = await service.TogglePlayPauseAsync();
            Assert.True(toggled);
        }

        Assert.Equal(10, session.PlayCalls);
        Assert.Equal(10, session.PauseCalls);
        Assert.Equal(MediaPlaybackStatus.Paused, service.CurrentTrack.Status);
    }

    [Fact]
    public async Task MediaPropertiesChanged_FiresTrackInfoChangedEvent()
    {
        var session = new FakeSmtcSession
        {
            Properties = new SmtcMediaPropertiesSnapshot { Title = "Initial Title", Artist = "Initial Artist" }
        };

        var manager = new FakeSmtcSessionManager { CurrentSession = session };
        using var service = new WinRtMediaService(manager);
        await service.RefreshAsync();

        MediaTrackInfo? eventTrack = null;
        service.TrackInfoChanged += (sender, track) => eventTrack = track;

        session.Properties = new SmtcMediaPropertiesSnapshot { Title = "New Title", Artist = "New Artist" };
        session.TriggerMediaPropertiesChanged();

        // Allow async handler to execute
        for (int i = 0; i < 20 && (eventTrack == null || eventTrack.Title != "New Title"); i++)
        {
            await Task.Delay(25);
        }

        Assert.NotNull(eventTrack);
        Assert.Equal("New Title", eventTrack!.Title);
        Assert.Equal("New Artist", eventTrack.Artist);
    }

    [Fact]
    public async Task CurrentSessionChanged_ToNull_ResetsToEmptyAndFiresEvent()
    {
        var session = new FakeSmtcSession
        {
            Properties = new SmtcMediaPropertiesSnapshot { Title = "Song", Artist = "Artist" }
        };

        var manager = new FakeSmtcSessionManager { CurrentSession = session };
        using var service = new WinRtMediaService(manager);
        await service.RefreshAsync();
        Assert.True(service.CurrentTrack.IsActiveSession);

        MediaTrackInfo? eventTrack = null;
        service.TrackInfoChanged += (sender, track) => eventTrack = track;

        manager.TriggerCurrentSessionChanged(null);

        for (int i = 0; i < 20 && service.CurrentTrack.IsActiveSession; i++)
        {
            await Task.Delay(25);
        }

        Assert.False(service.CurrentTrack.IsActiveSession);
        Assert.Equal(MediaPlaybackStatus.Stopped, service.CurrentTrack.Status);
        Assert.Equal(string.Empty, service.CurrentTrack.Title);
        Assert.True(session.IsDisposed);
    }

    [Fact]
    public async Task CurrentSessionChanged_OldSessionUnhooked_NoLongerTriggersUpdates()
    {
        var session1 = new FakeSmtcSession
        {
            Properties = new SmtcMediaPropertiesSnapshot { Title = "Track 1" }
        };
        var session2 = new FakeSmtcSession
        {
            Properties = new SmtcMediaPropertiesSnapshot { Title = "Track 2" }
        };

        var manager = new FakeSmtcSessionManager { CurrentSession = session1 };
        using var service = new WinRtMediaService(manager);
        await service.RefreshAsync();
        Assert.Equal("Track 1", service.CurrentTrack.Title);

        manager.TriggerCurrentSessionChanged(session2);
        for (int i = 0; i < 20 && service.CurrentTrack.Title != "Track 2"; i++)
        {
            await Task.Delay(25);
        }
        Assert.Equal("Track 2", service.CurrentTrack.Title);
        Assert.True(session1.IsDisposed);

        // Mutating session1 properties must not affect service
        session1.Properties = new SmtcMediaPropertiesSnapshot { Title = "Stale Track 1" };
        session1.TriggerMediaPropertiesChanged();
        await Task.Delay(50);

        Assert.Equal("Track 2", service.CurrentTrack.Title);
    }

    [Fact]
    public async Task MonotonicSequenceToken_DiscardsOutdatedAsyncUpdate()
    {
        var session = new FakeSmtcSession
        {
            Properties = new SmtcMediaPropertiesSnapshot { Title = "Initial" }
        };

        var manager = new FakeSmtcSessionManager { CurrentSession = session };
        using var service = new WinRtMediaService(manager);
        await service.RefreshAsync();

        // First update will be delayed by 150ms
        session.GetPropertiesDelayMs = 150;
        session.Properties = new SmtcMediaPropertiesSnapshot { Title = "Slow Stale Update" };
        session.TriggerMediaPropertiesChanged();

        // After 20ms, dispatch a second, faster update (0ms delay)
        await Task.Delay(20);
        session.GetPropertiesDelayMs = 0;
        session.Properties = new SmtcMediaPropertiesSnapshot { Title = "Fast Fresh Update" };
        session.TriggerMediaPropertiesChanged();

        // Wait for both to complete
        await Task.Delay(250);

        // The faster, newer update must win; the slow older update must have been discarded
        Assert.Equal("Fast Fresh Update", service.CurrentTrack.Title);
    }

    [Fact]
    public async Task TransportCommand_WhenSessionThrows_ShieldsExceptionAndReturnsFalse()
    {
        var session = new FakeSmtcSession
        {
            PlaybackInfo = new SmtcPlaybackInfoSnapshot
            {
                Status = MediaPlaybackStatus.Paused,
                CanPlay = true,
                CanPause = true,
                CanSkipNext = true,
                CanSkipPrevious = true
            },
            ShouldThrowOnCommand = true
        };

        var manager = new FakeSmtcSessionManager { CurrentSession = session };
        using var service = new WinRtMediaService(manager);
        await service.RefreshAsync();

        bool play = await service.PlayAsync();
        bool pause = await service.PauseAsync();
        bool next = await service.SkipNextAsync();
        bool prev = await service.SkipPreviousAsync();

        Assert.False(play);
        Assert.False(pause);
        Assert.False(next);
        Assert.False(prev);
    }

    [Fact]
    public async Task Dispose_CleansUpSessionAndSetsIsAvailableFalse()
    {
        var session = new FakeSmtcSession();
        var manager = new FakeSmtcSessionManager { CurrentSession = session };
        var service = new WinRtMediaService(manager);
        await service.RefreshAsync();

        service.Dispose();

        Assert.False(service.IsAvailable);
        Assert.False(await service.PlayAsync());
        Assert.False(await service.PauseAsync());
        Assert.False(await service.TogglePlayPauseAsync());
        Assert.True(session.IsDisposed);
        Assert.True(manager.IsDisposed);
    }
}
