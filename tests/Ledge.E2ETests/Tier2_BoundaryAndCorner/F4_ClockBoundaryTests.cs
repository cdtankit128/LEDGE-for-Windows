using Ledge.Core.Services;

namespace Ledge.E2ETests.Tier2_BoundaryAndCorner;

public class F4_ClockBoundaryTests
{
    private class TestTimeProvider : TimeProvider
    {
        private DateTime _localTime;

        public TestTimeProvider(DateTime localTime)
        {
            _localTime = localTime;
        }

        public void SetLocalTime(DateTime localTime) => _localTime = localTime;

        public override DateTimeOffset GetUtcNow()
        {
            var offset = TimeZoneInfo.Local.GetUtcOffset(_localTime);
            var localDto = new DateTimeOffset(_localTime, offset);
            return localDto.ToUniversalTime();
        }

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Local;
    }

    [Fact]
    public void F4_B1_SecondRollover_PrecisionAlignedWithin25ms()
    {
        // R3: ClockService calculates precise rollover delay to boundary
        using var clock = new ClockService(autoStart: false);

        // Boundary cases: exact second (0ms), quarter-second (250ms), near-second (999ms)
        var atStart = new DateTime(2026, 1, 1, 12, 0, 0, 0);
        int delay0 = ClockService.CalculateDelayToNextSecond(atStart);
        delay0.Should().Be(1000);

        var atQuarter = new DateTime(2026, 1, 1, 12, 0, 0, 250);
        int delay250 = ClockService.CalculateDelayToNextSecond(atQuarter);
        delay250.Should().Be(750);
        ((atQuarter.Millisecond + delay250) % 1000).Should().Be(0);

        var atEnd = new DateTime(2026, 1, 1, 12, 0, 0, 999);
        int delay999 = ClockService.CalculateDelayToNextSecond(atEnd);
        delay999.Should().Be(1);
        ((atEnd.Millisecond + delay999) % 1000).Should().Be(0);

        // Live ClockService instance verification
        DateTime liveNow = clock.Now;
        int liveDelay = ClockService.CalculateDelayToNextSecond(liveNow);
        liveDelay.Should().BeInRange(1, 1000);
        ((liveNow.Millisecond + liveDelay) % 1000).Should().Be(0);
    }

    [Fact]
    public void F4_B2_MidnightTransition_SynchronouslyUpdatesDate()
    {
        // R3: ClockService.FormatDate() updates synchronously across midnight 00:00:00
        var timeProvider = new TestTimeProvider(new DateTime(2026, 12, 31, 23, 59, 59));
        using var clock = new ClockService(timeProvider, autoStart: false);

        string dateBefore = clock.FormatDate("yyyy-MM-dd");
        dateBefore.Should().Be("2026-12-31");

        // Advance 1 second into new year
        timeProvider.SetLocalTime(new DateTime(2027, 1, 1, 0, 0, 0));

        string dateAfter = clock.FormatDate("yyyy-MM-dd");
        dateAfter.Should().Be("2027-01-01");

        // Direct DateTime overload verification
        clock.FormatDate(new DateTime(2026, 12, 31, 23, 59, 59), "yyyy-MM-dd").Should().Be("2026-12-31");
        clock.FormatDate(new DateTime(2027, 1, 1, 0, 0, 0), "yyyy-MM-dd").Should().Be("2027-01-01");
    }

    [Fact]
    public void F4_B3_DaylightSavingsTime_UtcOffsetShift_DoesNotThrow()
    {
        // R3: ClockService.FormatTime() handles timezone/DST transitions cleanly without throwing
        using var clock = new ClockService(autoStart: false);
        Action act = () =>
        {
            var easternTz = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");

            // DST Spring Forward: 2026-03-08 07:00:00 UTC is 03:00:00 EDT (clock skipped 2:00 AM)
            var utcSpring = new DateTimeOffset(2026, 3, 8, 7, 0, 0, TimeSpan.Zero);
            DateTime easternSpringTime = TimeZoneInfo.ConvertTime(utcSpring, easternTz).DateTime;
            string timeSpring = clock.FormatTime(easternSpringTime, "HH:mm");
            timeSpring.Should().Be("03:00");

            // DST Fall Back: 2026-11-01 06:00:00 UTC is 01:00:00 EST (clock fell back)
            var utcFall = new DateTimeOffset(2026, 11, 1, 6, 0, 0, TimeSpan.Zero);
            DateTime easternFallTime = TimeZoneInfo.ConvertTime(utcFall, easternTz).DateTime;
            string timeFall = clock.FormatTime(easternFallTime, "HH:mm");
            timeFall.Should().Be("01:00");

            // Live instance formatting
            string liveTime = clock.FormatTime("t");
            liveTime.Should().NotBeNullOrWhiteSpace();
        };

        act.Should().NotThrow();
    }

    [Fact]
    public void F4_B4_LeapDay_February29_FormatsCorrectly()
    {
        // R3: ClockService formats leap day (Feb 29, 2028) cleanly
        var leapDayProvider = new TestTimeProvider(new DateTime(2028, 2, 29, 14, 30, 0));
        using var clock = new ClockService(leapDayProvider, autoStart: false);

        string formattedDate = clock.FormatDate("yyyy-MM-dd");
        string formattedTime = clock.FormatTime("HH:mm");

        formattedDate.Should().Be("2028-02-29");
        formattedTime.Should().Be("14:30");

        // Direct DateTime overload verification
        var leapDt = new DateTime(2028, 2, 29, 14, 30, 0);
        clock.FormatDate(leapDt, "yyyy-MM-dd").Should().Be("2028-02-29");
        clock.FormatTime(leapDt, "HH:mm").Should().Be("14:30");
    }

    [Fact]
    public void F4_B5_InvalidOrNullFormatString_FallsBackToStandard()
    {
        // R3: Null, whitespace, or invalid format string (FormatException) defaults to standard format
        using var clock = new ClockService(autoStart: false);

        string nullTime = clock.FormatTime(null!);
        string emptyTime = clock.FormatTime("   ");
        string invalidTime = clock.FormatTime("%"); // Lone % is an invalid custom format specifier in .NET throwing FormatException

        nullTime.Should().Be(clock.Now.ToString("t"));
        emptyTime.Should().Be(clock.Now.ToString("t"));
        invalidTime.Should().Be(clock.Now.ToString("t"));

        string nullDate = clock.FormatDate(null!);
        string emptyDate = clock.FormatDate("   ");
        string invalidDate = clock.FormatDate("%");

        nullDate.Should().Be(clock.Now.ToString("D"));
        emptyDate.Should().Be(clock.Now.ToString("D"));
        invalidDate.Should().Be(clock.Now.ToString("D"));

        // Overloads with explicit DateTime
        var testDt = new DateTime(2026, 5, 10, 15, 30, 45);
        clock.FormatTime(testDt, null!).Should().Be(testDt.ToString("t"));
        clock.FormatTime(testDt, "   ").Should().Be(testDt.ToString("t"));
        clock.FormatTime(testDt, "%").Should().Be(testDt.ToString("t"));

        clock.FormatDate(testDt, null!).Should().Be(testDt.ToString("D"));
        clock.FormatDate(testDt, "   ").Should().Be(testDt.ToString("D"));
        clock.FormatDate(testDt, "%").Should().Be(testDt.ToString("D"));
    }
}
