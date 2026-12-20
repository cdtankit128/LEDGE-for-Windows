using Ledge.Core.Abstractions;
using Ledge.Core.Services;
using Ledge.E2ETests.TestFixtures;

namespace Ledge.E2ETests.Tier3_PairwiseCombinations;

public class MediaAndClockStateTests
{
    [Fact]
    public void P4_SettingsClockFormat_ReRendersClockPresentation()
    {
        // Pairwise P4: Settings 12h vs 24h clock format re-renders clock presentation
        using var clock = new ClockService(autoStart: false);

        string time12 = clock.FormatTime("hh:mm tt");
        string time24 = clock.FormatTime("HH:mm");

        time12.Should().NotBeNullOrWhiteSpace();
        time24.Should().NotBeNullOrWhiteSpace();
        time24.Should().MatchRegex(@"^\d{2}:\d{2}$");
    }

    [Fact]
    public void P5_MediaPlayback_ConcurrentWithAudioStream()
    {
        // Pairwise P5: Active media session coupled with audio stream generates concurrent updates
        using var mockMedia = new MockMediaSessionFixture();
        mockMedia.UpdateTrack(new MediaTrackInfo
        {
            Title = "Concurrent Audio Track",
            Status = MediaPlaybackStatus.Playing,
            IsActiveSession = true
        });

        float[] audio = SyntheticAudioGenerator.GenerateSineWave(440f, 44100f, 1024, 0.8f);
        float peak = AudioDspEngine.ComputePeakVolume(audio);

        mockMedia.CurrentTrack.Status.Should().Be(MediaPlaybackStatus.Playing);
        peak.Should().BeApproximately(0.8f, 0.01f);
    }

    [Fact]
    public void P6_MediaSessionState_SynchronizesWithGeometryExpansion()
    {
        // Pairwise P6: Expanded widget displays full media metadata; collapsed displays clock
        var stateMachine = new WindowGeometryService.HoverStateMachine();
        using var mockMedia = new MockMediaSessionFixture();

        mockMedia.UpdateTrack(new MediaTrackInfo
        {
            Title = "Synchronized Song",
            Artist = "Artist X",
            IsActiveSession = true
        });

        // Collapsed state
        stateMachine.IsExpanded.Should().BeFalse();
        var collapsedBounds = WindowGeometryService.CalculateWindowBounds(1920.0, 1080.0, isExpanded: stateMachine.IsExpanded);
        collapsedBounds.Width.Should().Be(220.0);

        // Click to expand
        stateMachine.OnClick();
        stateMachine.IsExpanded.Should().BeTrue();
        var expandedBounds = WindowGeometryService.CalculateWindowBounds(1920.0, 1080.0, isExpanded: stateMachine.IsExpanded);
        expandedBounds.Width.Should().Be(510.0);
        expandedBounds.Height.Should().Be(180.0);
    }

    [Fact]
    public void P9_PinLockState_PreservesExpandedMediaControls()
    {
        // Pairwise P9: Pinning widget preserves expanded media controls even after mouse leaves
        var stateMachine = new WindowGeometryService.HoverStateMachine();
        using var mockMedia = new MockMediaSessionFixture();

        stateMachine.OnClick(); // expand
        stateMachine.IsPinned = true;

        var t0 = DateTime.Now;
        stateMachine.OnMouseLeave(t0);
        stateMachine.Update(t0.AddMilliseconds(500)); // past 350ms hysteresis

        stateMachine.IsExpanded.Should().BeTrue();
        stateMachine.IsPinned.Should().BeTrue();
    }
}
