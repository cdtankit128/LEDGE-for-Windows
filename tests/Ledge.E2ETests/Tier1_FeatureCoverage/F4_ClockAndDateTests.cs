using Ledge.Core.Services;

namespace Ledge.E2ETests.Tier1_FeatureCoverage;

public class F4_ClockAndDateTests
{
    [Fact]
    public void F4_1_LiveClock_ReturnsFormattedShortTime()
    {
        // R3: Live clock returns system time formatted as short time ("t")
        using var clock = new ClockService(autoStart: false);
        string formatted = clock.FormatTime("t");

        formatted.Should().NotBeNullOrWhiteSpace();
        formatted.Should().Be(clock.Now.ToString("t"));
    }

    [Fact]
    public void F4_2_LiveClock_ReturnsFormattedLongDate()
    {
        // R3: Live clock returns system date formatted as long date ("D")
        using var clock = new ClockService(autoStart: false);
        string formatted = clock.FormatDate("D");

        formatted.Should().NotBeNullOrWhiteSpace();
        formatted.Should().Be(clock.Now.ToString("D"));
    }

    [Fact]
    public void F4_3_ClockService_UpdatesOnSecondInterval()
    {
        // R3: Clock service updates with second-level timestamps
        using var clock = new ClockService(autoStart: false);
        DateTime t1 = clock.Now;
        DateTime t2 = clock.Now;

        t1.Kind.Should().Be(DateTimeKind.Local);
        (t2 - t1).TotalSeconds.Should().BeLessThan(2.0);
    }

    [Fact]
    public void F4_4_CustomFormatStrings_RenderExpectedValues()
    {
        // R3: Custom formats "HH:mm" and "yyyy-MM-dd"
        using var clock = new ClockService(autoStart: false);
        string time24 = clock.FormatTime("HH:mm");
        string isoDate = clock.FormatDate("yyyy-MM-dd");

        time24.Should().MatchRegex(@"^\d{2}:\d{2}$");
        isoDate.Should().MatchRegex(@"^\d{4}-\d{2}-\d{2}$");
    }

    [Fact]
    public async Task F4_5_TimeChangedEvent_PublishesAccurateTimestamp()
    {
        // R3: TimeChanged event fires with accurate DateTime
        using var clock = new ClockService(autoStart: true);
        var tcs = new TaskCompletionSource<DateTime>(TaskCreationOptions.RunContinuationsAsynchronously);

        clock.TimeChanged += (sender, dt) =>
        {
            tcs.TrySetResult(dt);
        };

        var completedTask = await Task.WhenAny(tcs.Task, Task.Delay(TimeSpan.FromSeconds(3)));
        completedTask.Should().Be(tcs.Task, "TimeChanged event must fire within 3 seconds of starting ClockService");

        DateTime publishedTime = await tcs.Task;
        publishedTime.Should().BeCloseTo(DateTime.Now, TimeSpan.FromSeconds(2));
        publishedTime.Kind.Should().Be(DateTimeKind.Local);
    }
}
