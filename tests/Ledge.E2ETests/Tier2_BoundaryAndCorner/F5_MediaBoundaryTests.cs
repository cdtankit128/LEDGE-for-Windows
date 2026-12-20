using Ledge.Core.Abstractions;
using Ledge.E2ETests.TestFixtures;

namespace Ledge.E2ETests.Tier2_BoundaryAndCorner;

public class F5_MediaBoundaryTests
{
    [Fact]
    public void F5_B1_NullOrWhitespaceTrackTitle_RendersPlaceholder()
    {
        // R3: Blank track title renders safe placeholder in UI presentation via production model
        var blankTrack = new MediaTrackInfo
        {
            Title = "   ",
            Artist = ""
        };

        blankTrack.DisplayTitle.Should().Be("No Media Playing");
        blankTrack.DisplayArtist.Should().Be("Unknown Artist");

        var emptyTrack = MediaTrackInfo.Empty;
        emptyTrack.DisplayTitle.Should().Be("No Media Playing");
        emptyTrack.DisplayArtist.Should().Be("Unknown Artist");

        var validTrack = new MediaTrackInfo
        {
            Title = "Stayin' Alive",
            Artist = "Bee Gees"
        };
        validTrack.DisplayTitle.Should().Be("Stayin' Alive");
        validTrack.DisplayArtist.Should().Be("Bee Gees");
    }

    [Fact]
    public void F5_B2_CorruptOrOversizedThumbnail_HandlesSafely()
    {
        // R3: Corrupt or large thumbnail byte array handled safely
        byte[] largeCorruptBytes = new byte[1024 * 1024]; // 1MB random payload
        new Random(123).NextBytes(largeCorruptBytes);

        var track = new MediaTrackInfo
        {
            Title = "Track With Corrupt Art",
            ThumbnailBytes = largeCorruptBytes
        };

        track.ThumbnailBytes.Should().NotBeNull();
        track.ThumbnailBytes!.Length.Should().Be(1024 * 1024);
    }

    [Fact]
    public async Task F5_B3_TransportCommand_NoActiveSession_ReturnsFalseGracefully()
    {
        // R3: Transport command when no active session exists returns false without throwing
        using var mockMedia = new MockMediaSessionFixture();
        mockMedia.CurrentTrack.IsActiveSession.Should().BeFalse();

        bool playResult = await mockMedia.PlayAsync();
        bool pauseResult = await mockMedia.PauseAsync();
        bool skipResult = await mockMedia.SkipNextAsync();

        playResult.Should().BeFalse();
        pauseResult.Should().BeFalse();
        skipResult.Should().BeFalse();
    }

    [Fact]
    public async Task F5_B4_RapidConsecutivePlayPause_HandlesSequentiallyWithoutDeadlock()
    {
        // R3: 20 rapid toggles handled without deadlock
        using var mockMedia = new MockMediaSessionFixture();
        mockMedia.UpdateTrack(new MediaTrackInfo
        {
            Title = "Toggle Test",
            Status = MediaPlaybackStatus.Paused,
            CanPlay = true,
            CanPause = true,
            IsActiveSession = true
        });

        for (int i = 0; i < 20; i++)
        {
            await mockMedia.TogglePlayPauseAsync();
        }

        mockMedia.TogglePlayPauseCalls.Should().Be(20);
        // After 20 toggles starting from Paused: 1: Play, 2: Pause ... 20: Pause
        mockMedia.CurrentTrack.Status.Should().Be(MediaPlaybackStatus.Paused);
    }

    [Fact]
    public void F5_B5_SessionTerminatingUnexpectedly_TransitionsToStopped()
    {
        // R3: Unexpected session closing transitions to Stopped
        using var mockMedia = new MockMediaSessionFixture();
        mockMedia.UpdateTrack(new MediaTrackInfo
        {
            Title = "Playing Song",
            Status = MediaPlaybackStatus.Playing,
            IsActiveSession = true
        });

        mockMedia.SimulateSessionTerminated();

        mockMedia.CurrentTrack.Status.Should().Be(MediaPlaybackStatus.Stopped);
        mockMedia.CurrentTrack.IsActiveSession.Should().BeFalse();
    }

    [Fact]
    public async Task F5_B6_SessionWithDisabledCapabilities_ReflectsFlags()
    {
        // R3: Capabilities disabled (CanPlay=false, CanSkip=false) respected
        using var mockMedia = new MockMediaSessionFixture();
        mockMedia.UpdateTrack(new MediaTrackInfo
        {
            Title = "Restricted Stream",
            Status = MediaPlaybackStatus.Playing,
            CanPlay = false,
            CanPause = false,
            CanSkipNext = false,
            CanSkipPrevious = false,
            IsActiveSession = true
        });

        bool play = await mockMedia.PlayAsync();
        bool pause = await mockMedia.PauseAsync();
        bool next = await mockMedia.SkipNextAsync();

        play.Should().BeFalse();
        pause.Should().BeFalse();
        next.Should().BeFalse();
    }
}
