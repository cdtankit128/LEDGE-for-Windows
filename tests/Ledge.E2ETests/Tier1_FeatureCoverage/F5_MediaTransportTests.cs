using Ledge.Core.Abstractions;
using Ledge.E2ETests.TestFixtures;

namespace Ledge.E2ETests.Tier1_FeatureCoverage;

public class F5_MediaTransportTests
{
    [Fact]
    public void F5_1_MediaService_ExposesEmptyIdleTrackInfo_WhenNoSession()
    {
        // R3: Idle state presents empty/safe placeholder metadata
        using var mockMedia = new MockMediaSessionFixture();

        mockMedia.CurrentTrack.Should().NotBeNull();
        mockMedia.CurrentTrack.Title.Should().BeEmpty();
        mockMedia.CurrentTrack.Artist.Should().BeEmpty();
        mockMedia.CurrentTrack.AlbumTitle.Should().BeEmpty();
        mockMedia.CurrentTrack.Status.Should().Be(MediaPlaybackStatus.Stopped);
        mockMedia.CurrentTrack.IsActiveSession.Should().BeFalse();
    }

    [Fact]
    public void F5_2_TrackInfo_HoldsTitleArtistAlbum()
    {
        // R3: Metadata record holds Title, Artist, AlbumTitle
        var track = new MediaTrackInfo
        {
            Title = "Starboy",
            Artist = "The Weeknd",
            AlbumTitle = "Starboy",
            Status = MediaPlaybackStatus.Playing,
            CanPlay = true,
            CanPause = true,
            CanSkipNext = true,
            CanSkipPrevious = true,
            IsActiveSession = true
        };

        track.Title.Should().Be("Starboy");
        track.Artist.Should().Be("The Weeknd");
        track.AlbumTitle.Should().Be("Starboy");
        track.Status.Should().Be(MediaPlaybackStatus.Playing);
        track.IsActiveSession.Should().BeTrue();
    }

    [Fact]
    public void F5_3_PlaybackStatus_ReflectsPlayingPausedStopped()
    {
        // R3: Status enum maps Playing, Paused, Stopped
        using var mockMedia = new MockMediaSessionFixture();

        mockMedia.SetPlaybackStatus(MediaPlaybackStatus.Playing);
        mockMedia.CurrentTrack.Status.Should().Be(MediaPlaybackStatus.Playing);

        mockMedia.SetPlaybackStatus(MediaPlaybackStatus.Paused);
        mockMedia.CurrentTrack.Status.Should().Be(MediaPlaybackStatus.Paused);

        mockMedia.SetPlaybackStatus(MediaPlaybackStatus.Stopped);
        mockMedia.CurrentTrack.Status.Should().Be(MediaPlaybackStatus.Stopped);
    }

    [Fact]
    public async Task F5_4_PlayCommand_DispatchesSuccessfully()
    {
        // R3: PlayAsync() dispatches transport play command
        using var mockMedia = new MockMediaSessionFixture();
        mockMedia.UpdateTrack(new MediaTrackInfo
        {
            Title = "Test Song",
            Artist = "Test Artist",
            Status = MediaPlaybackStatus.Paused,
            CanPlay = true,
            IsActiveSession = true
        });

        bool success = await mockMedia.PlayAsync();

        success.Should().BeTrue();
        mockMedia.PlayCalls.Should().Be(1);
        mockMedia.CurrentTrack.Status.Should().Be(MediaPlaybackStatus.Playing);
    }

    [Fact]
    public async Task F5_5_PauseCommand_DispatchesSuccessfully()
    {
        // R3: PauseAsync() dispatches transport pause command
        using var mockMedia = new MockMediaSessionFixture();
        mockMedia.UpdateTrack(new MediaTrackInfo
        {
            Title = "Test Song",
            Artist = "Test Artist",
            Status = MediaPlaybackStatus.Playing,
            CanPause = true,
            IsActiveSession = true
        });

        bool success = await mockMedia.PauseAsync();

        success.Should().BeTrue();
        mockMedia.PauseCalls.Should().Be(1);
        mockMedia.CurrentTrack.Status.Should().Be(MediaPlaybackStatus.Paused);
    }

    [Fact]
    public async Task F5_6_SkipCommands_DispatchSuccessfully()
    {
        // R3: SkipNextAsync and SkipPreviousAsync dispatch successfully
        using var mockMedia = new MockMediaSessionFixture();
        mockMedia.UpdateTrack(new MediaTrackInfo
        {
            Title = "Song A",
            Artist = "Artist A",
            CanSkipNext = true,
            CanSkipPrevious = true,
            IsActiveSession = true
        });

        bool nextSuccess = await mockMedia.SkipNextAsync();
        bool prevSuccess = await mockMedia.SkipPreviousAsync();

        nextSuccess.Should().BeTrue();
        prevSuccess.Should().BeTrue();
        mockMedia.SkipNextCalls.Should().Be(1);
        mockMedia.SkipPreviousCalls.Should().Be(1);
    }
}
