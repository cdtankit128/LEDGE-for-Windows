namespace Ledge.Tests;

using System;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using Ledge.Core.Services;
using Ledge.Tests.Mocks;

public class ClockServiceTests
{
    [Fact]
    public void FormatTime_WithDefaultFormat_ReturnsShortTimeString()
    {
        var fixedTime = new DateTime(2026, 11, 20, 14, 30, 45);
        var fakeTime = new FakeTimeProvider(fixedTime);
        using var clock = new ClockService(fakeTime, autoStart: false);

        var result = clock.FormatTime();
        Assert.Equal(fixedTime.ToString("t"), result);
    }

    [Fact]
    public void FormatTime_WithCustomFormat_ReturnsExpectedFormat()
    {
        var fixedTime = new DateTime(2026, 11, 20, 14, 30, 45);
        var fakeTime = new FakeTimeProvider(fixedTime);
        using var clock = new ClockService(fakeTime, autoStart: false);

        var result = clock.FormatTime("HH:mm:ss");
        Assert.Equal("14:30:45", result);
    }

    [Fact]
    public void FormatTime_WithNullOrWhitespaceFormat_FallsBackToStandardShortTime()
    {
        var fixedTime = new DateTime(2026, 11, 20, 9, 15, 0);
        var fakeTime = new FakeTimeProvider(fixedTime);
        using var clock = new ClockService(fakeTime, autoStart: false);

        Assert.Equal(fixedTime.ToString("t"), clock.FormatTime(null!));
        Assert.Equal(fixedTime.ToString("t"), clock.FormatTime("   "));
    }

    [Fact]
    public void FormatTime_WithInvalidFormatString_FallsBackGracefullyWithoutThrowing()
    {
        var fixedTime = new DateTime(2026, 11, 20, 10, 0, 0);
        var fakeTime = new FakeTimeProvider(fixedTime);
        using var clock = new ClockService(fakeTime, autoStart: false);

        var result = clock.FormatTime("invalid_format_###%%");
        Assert.Equal(fixedTime.ToString("t"), result);
    }

    [Fact]
    public void FormatDate_WithDefaultFormat_ReturnsLongDateString()
    {
        var fixedTime = new DateTime(2026, 11, 20, 14, 30, 45);
        var fakeTime = new FakeTimeProvider(fixedTime);
        using var clock = new ClockService(fakeTime, autoStart: false);

        var result = clock.FormatDate();
        Assert.Equal(fixedTime.ToString("D"), result);
    }

    [Fact]
    public void FormatDate_WithCustomFormat_ReturnsExpectedFormat()
    {
        var fixedTime = new DateTime(2026, 11, 20, 14, 30, 45);
        var fakeTime = new FakeTimeProvider(fixedTime);
        using var clock = new ClockService(fakeTime, autoStart: false);

        var result = clock.FormatDate("yyyy-MM-dd");
        Assert.Equal("2026-11-20", result);
    }

    [Fact]
    public void FormatDate_WithNullOrWhitespaceFormat_FallsBackToStandardLongDate()
    {
        var fixedTime = new DateTime(2026, 11, 20, 14, 30, 45);
        var fakeTime = new FakeTimeProvider(fixedTime);
        using var clock = new ClockService(fakeTime, autoStart: false);

        Assert.Equal(fixedTime.ToString("D"), clock.FormatDate(null!));
        Assert.Equal(fixedTime.ToString("D"), clock.FormatDate(""));
    }

    [Fact]
    public void FormatDate_WithInvalidFormatString_FallsBackGracefullyWithoutThrowing()
    {
        var fixedTime = new DateTime(2026, 11, 20, 14, 30, 45);
        var fakeTime = new FakeTimeProvider(fixedTime);
        using var clock = new ClockService(fakeTime, autoStart: false);

        var result = clock.FormatDate("%%invalid_specifier%%");
        Assert.Equal(fixedTime.ToString("D"), result);
    }

    [Fact]
    public void FormatDate_OnLeapDay_FormatsCorrectly()
    {
        var leapTime = new DateTime(2024, 2, 29, 12, 0, 0);
        var fakeTime = new FakeTimeProvider(leapTime);
        using var clock = new ClockService(fakeTime, autoStart: false);

        Assert.Equal("2024-02-29", clock.FormatDate("yyyy-MM-dd"));
    }

    [Fact]
    public void FormatDate_AtMidnightTransition_UpdatesDateSynchronously()
    {
        var fakeTime = new FakeTimeProvider(new DateTime(2026, 12, 31, 23, 59, 59));
        using var clock = new ClockService(fakeTime, autoStart: false);

        Assert.Equal("2026-12-31", clock.FormatDate("yyyy-MM-dd"));

        fakeTime.SetLocalTime(new DateTime(2027, 1, 1, 0, 0, 0));
        Assert.Equal("2027-01-01", clock.FormatDate("yyyy-MM-dd"));
        Assert.Equal(new DateTime(2027, 1, 1, 0, 0, 0).ToString("t"), clock.FormatTime());
    }

    [Fact]
    public void Now_ReturnsCurrentLocalTimeAccurately()
    {
        using var clock = new ClockService(TimeProvider.System, autoStart: false);
        var diff = Math.Abs((DateTime.Now - clock.Now).TotalSeconds);
        Assert.True(diff < 1.0);
    }

    [Fact]
    public async Task TimeChanged_FiresOnSecondRollover_WithSystemTimer()
    {
        using var clock = new ClockService(TimeProvider.System, autoStart: true);
        var tcs = new TaskCompletionSource<DateTime>();

        clock.TimeChanged += (s, time) => tcs.TrySetResult(time);

        var completedTask = await Task.WhenAny(tcs.Task, Task.Delay(2500));
        Assert.Same(tcs.Task, completedTask);

        var triggeredTime = await tcs.Task;
        // Verify rollover fired within reasonable distance of zero ms
        Assert.True(triggeredTime.Millisecond < 150 || triggeredTime.Millisecond > 950);
    }

    [Fact]
    public void Dispose_StopsTimerAndSuppressesFurtherEvents()
    {
        using var clock = new ClockService(TimeProvider.System, autoStart: true);
        clock.Dispose();

        int eventCount = 0;
        clock.TimeChanged += (s, e) => Interlocked.Increment(ref eventCount);

        Thread.Sleep(1200);
        Assert.Equal(0, eventCount);

        // Multiple dispose calls are safe and idempotent
        clock.Dispose();
    }
}
