namespace Ledge.Core.Abstractions;

public enum MediaPlaybackStatus
{
    Unknown = 0,
    Closed = 1,
    Stopped = 2,
    Playing = 3,
    Paused = 4,
    Changing = 5
}

public sealed record MediaTrackInfo
{
    public string Title { get; init; } = string.Empty;
    public string Artist { get; init; } = string.Empty;
    public string AlbumTitle { get; init; } = string.Empty;
    public byte[]? ThumbnailBytes { get; init; }
    public MediaPlaybackStatus Status { get; init; } = MediaPlaybackStatus.Stopped;
    public bool CanPlay { get; init; }
    public bool CanPause { get; init; }
    public bool CanSkipNext { get; init; }
    public bool CanSkipPrevious { get; init; }
    public bool IsActiveSession { get; init; }

    public TimeSpan Position { get; init; } = TimeSpan.Zero;
    public TimeSpan Duration { get; init; } = TimeSpan.Zero;
    public bool CanSeek { get; init; }

    public double PositionPercent => Duration.TotalSeconds > 0 ? Math.Clamp(Position.TotalSeconds / Duration.TotalSeconds, 0.0, 1.0) : 0.0;
    public string PositionText => FormatTimeSpan(Position);
    public string DurationText => FormatTimeSpan(Duration);

    private static string FormatTimeSpan(TimeSpan ts)
    {
        if (ts.TotalHours >= 1)
            return ts.ToString(@"h\:mm\:ss");
        return ts.ToString(@"m\:ss");
    }

    public string DisplayTitle => string.IsNullOrWhiteSpace(Title) ? "No Media Playing" : Title;
    public string DisplayArtist => string.IsNullOrWhiteSpace(Artist) ? "Unknown Artist" : Artist;

    public static MediaTrackInfo Empty { get; } = new()
    {
        Title = string.Empty,
        Artist = string.Empty,
        AlbumTitle = string.Empty,
        Status = MediaPlaybackStatus.Stopped,
        CanPlay = false,
        CanPause = false,
        CanSkipNext = false,
        CanSkipPrevious = false,
        IsActiveSession = false
    };
}
