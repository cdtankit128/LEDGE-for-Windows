using Ledge.Core.Abstractions;
using Ledge.Core.Services;
using Ledge.E2ETests.TestFixtures;

namespace Ledge.E2ETests.Tier4_RealWorldScenarios;

public class MusicPlaybackSessionWorkflowTests
{
    [Fact]
    public async Task Scenario2_MusicPlaybackSession_ExpandInteractAndCollapse()
    {
        // Scenario 2: Active Music Listening Session
        // 1. User launches media player; SMTC session discovered; track and status update to Playing.
        using var mockMedia = new MockMediaSessionFixture();
        mockMedia.UpdateTrack(new MediaTrackInfo
        {
            Title = "Blinding Lights",
            Artist = "The Weeknd",
            AlbumTitle = "After Hours",
            Status = MediaPlaybackStatus.Playing,
            CanPlay = true,
            CanPause = true,
            CanSkipNext = true,
            CanSkipPrevious = true,
            IsActiveSession = true
        });

        mockMedia.CurrentTrack.Status.Should().Be(MediaPlaybackStatus.Playing);
        mockMedia.CurrentTrack.Title.Should().Be("Blinding Lights");

        // 2. User hovers mouse over ledge: 150ms debounce passes, widget expands smoothly to 510x180.
        var stateMachine = new WindowGeometryService.HoverStateMachine();
        var t0 = new DateTime(2026, 11, 20, 15, 0, 0);
        stateMachine.OnMouseEnter(t0);
        stateMachine.Update(t0.AddMilliseconds(150));
        stateMachine.IsExpanded.Should().BeTrue();

        var expandedBounds = WindowGeometryService.CalculateWindowBounds(1920.0, 1080.0, isExpanded: stateMachine.IsExpanded);
        expandedBounds.Width.Should().Be(510.0);
        expandedBounds.Height.Should().Be(180.0);

        // 3. Audio capture renders 16-band spectrum visualizer and bass vibration glow.
        float[] bassAudio = SyntheticAudioGenerator.GenerateSineWave(60f, 44100f, 1024, 0.9f);
        float[] fft = AudioDspEngine.ComputeFftMagnitudes(bassAudio, 1024);
        float[] bands = AudioDspEngine.GroupIntoLogarithmicBands(fft, 16);
        bands.Length.Should().Be(16);
        bands[0].Should().BeGreaterThan(0.1f);

        // 4. User clicks Next button: transport command dispatches to SMTC.
        bool nextResult = await mockMedia.SkipNextAsync();
        nextResult.Should().BeTrue();
        mockMedia.SkipNextCalls.Should().Be(1);

        // 5. User moves mouse away: 350ms hysteresis passes, widget collapses back to 220x42.
        var t1 = t0.AddSeconds(5);
        stateMachine.OnMouseLeave(t1);
        stateMachine.Update(t1.AddMilliseconds(200)); // still inside hysteresis
        stateMachine.IsExpanded.Should().BeTrue();

        stateMachine.Update(t1.AddMilliseconds(350)); // hysteresis threshold reached
        stateMachine.IsExpanded.Should().BeFalse();

        var collapsedBounds = WindowGeometryService.CalculateWindowBounds(1920.0, 1080.0, isExpanded: stateMachine.IsExpanded);
        collapsedBounds.Width.Should().Be(220.0);
        collapsedBounds.Height.Should().Be(42.0);
    }
}
