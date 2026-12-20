namespace Ledge.Tests;

using System;
using Ledge.Core.Abstractions;
using Xunit;

public class MediaTimelineSeekingTests
{
    [Fact]
    public void MediaTrackInfo_PositionPercent_CalculatedCorrectly()
    {
        var track = new MediaTrackInfo
        {
            Title = "Song",
            Position = TimeSpan.FromSeconds(60),
            Duration = TimeSpan.FromSeconds(240),
            CanSeek = true
        };

        Assert.Equal(0.25, track.PositionPercent, 2);
        Assert.Equal("1:00", track.PositionText);
        Assert.Equal("4:00", track.DurationText);
    }

    [Fact]
    public void MediaTrackInfo_ZeroDuration_HandlesSafely()
    {
        var track = new MediaTrackInfo
        {
            Title = "Live Stream",
            Position = TimeSpan.FromSeconds(15),
            Duration = TimeSpan.Zero
        };

        Assert.Equal(0.0, track.PositionPercent);
        Assert.Equal("0:15", track.PositionText);
        Assert.Equal("0:00", track.DurationText);
    }

    [Fact]
    public void MediaTrackInfo_HoursFormat_FormatsWithHours()
    {
        var track = new MediaTrackInfo
        {
            Position = TimeSpan.FromSeconds(3665),
            Duration = TimeSpan.FromSeconds(7320)
        };

        Assert.Equal("1:01:05", track.PositionText);
        Assert.Equal("2:02:00", track.DurationText);
    }
}
